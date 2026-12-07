using OQuery;
using OQuery.Compilation.Expressions;
using OQuery.Compilation.Models;
using System.Text;

namespace OQuery.Compilation;

internal sealed record SqlStatement(string CommandText, IReadOnlyList<DbParameter> Parameters);

internal sealed class SqlStatementGenerator(ISqlDialect dialect)
{
    private IReadOnlyDictionary<string, IEntity> _entities = new Dictionary<string, IEntity>();
    private string? _projectionSourceAlias;
    private string? _recursiveSourceAlias;
    private Dictionary<FunctionSqlExpression, string>? _distinctWindowColumns;
    private bool _collapseWindows;

    public SqlStatement Generate(TableExpression query, IEnumerable<DbParameter> parameters)
    {
        var text = RenderQuery(query);
        dialect.ValidateSqlStatement(text);

        return new SqlStatement(text, parameters.ToArray());
    }

    public SqlStatement GenerateTotalRecords(
        TableExpression query,
        IEnumerable<DbParameter> parameters,
        int maximumRecords)
    {
        query.EnsureDefaultProjection();
        var limitedQuery = new TakeExpression(query.WithoutPaging(), maximumRecords);
        var alias = dialect.QuoteIdentifier("__bounded_count");
        var text = $"{RenderCommonTableExpressions(query)}SELECT COUNT(1)\nFROM ({RenderQuery(limitedQuery, includeCtes: false)}) AS {alias}";
        dialect.ValidateSqlStatement(text);

        return new SqlStatement(text, parameters.ToArray());
    }

    /// <summary>
    /// Builds the parts a dialect needs to write the target rows whose key columns match the
    /// rows selected by the key query. Each key pair is (target column, key alias).
    /// </summary>
    public KeyedWriteParts CreateKeyedWrite(
        TableExpression keyQuery,
        string targetTable,
        IReadOnlyList<(string TargetColumn, string KeyAlias)> keys,
        string assignments)
    {
        var (prefix, subquery) = RenderKeySource(keyQuery);
        var keyAlias = dialect.QuoteIdentifier(KeyAlias);
        var condition = string.Join(" AND ", keys.Select(key =>
            $"{keyAlias}.{dialect.QuoteIdentifier(key.KeyAlias)} = {targetTable}.{dialect.QuoteIdentifier(key.TargetColumn)}"));

        return new KeyedWriteParts(prefix, targetTable, assignments, subquery, keyAlias, condition);
    }

    private const string KeyAlias = "__keys";

    // Dialects that reject WITH in front of a write get the CTEs inlined into the key subquery.
    internal (string Prefix, string Subquery) RenderKeySource(TableExpression keyQuery)
    {
        var inline = !dialect.SupportsCteBeforeWrite;
        var sql = RenderQuery(keyQuery, includeCtes: inline);
        dialect.ValidateSqlStatement(sql);
        return (inline ? string.Empty : RenderCommonTableExpressions(keyQuery), sql);
    }

    private string RenderQuery(
        TableExpression query,
        bool exists = false,
        bool includeCtes = true,
        bool recursivePart = false)
    {
        var previousEntities = _entities;
        _entities = GetEntities(query, previousEntities);
        try
        {
            return RenderQueryCore(query, exists, includeCtes, recursivePart);
        }
        finally
        {
            _entities = previousEntities;
        }
    }

    private string RenderQueryCore(
        TableExpression query,
        bool exists = false,
        bool includeCtes = true,
        bool recursivePart = false)
    {
        query.EnsureDefaultProjection();
        if (!exists &&
            !recursivePart &&
            query is AggregateExpression aggregate &&
            aggregate.FunctionExpression?.Definition.Name.Equals("Count", StringComparison.OrdinalIgnoreCase) == true &&
            aggregate.SqlWhere.Concat(aggregate.SqlHaving).Any(expression => expression.ContainsProjectionAlias()))
            return RenderCountWithProjectionLayers(aggregate, includeCtes);
        if (!exists &&
            !recursivePart &&
            TryRenderProjectionLayers(query, includeCtes, out var layeredQuery))
            return layeredQuery;

        return RenderQueryCoreSingle(query, exists, includeCtes, recursivePart);
    }

    private string RenderQueryCoreSingle(
        TableExpression query,
        bool exists,
        bool includeCtes,
        bool recursivePart,
        IReadOnlyList<ProjectionItem>? projectionItemsOverride = null,
        IReadOnlyList<SqlExpression>? whereExpressionsOverride = null,
        IReadOnlyList<SqlExpression>? havingExpressionsOverride = null,
        bool includeTrailingClauses = true)
    {
        var previousRecursiveSourceAlias = _recursiveSourceAlias;
        _recursiveSourceAlias = recursivePart ? query.Alias : null;
        query.EnsureDefaultProjection();
        var projectionItems = projectionItemsOverride ?? query.ProjectionItems.ToArray();
        var whereExpressions = whereExpressionsOverride ?? query.SqlWhere;
        var havingExpressions = havingExpressionsOverride ?? query.SqlHaving;
        var hasGroupedAggregate = projectionItems
            .Any(item => item.Item.ContainsGroupedAggregate());

        var previousDistinctWindowColumns = _distinctWindowColumns;
        var previousCollapseWindows = _collapseWindows;
        // A DISTINCT query whose projections are partition keys and window aggregates over those keys is one grouped query.
        var collapsedGroupKeys = projectionItemsOverride is null && !exists && !recursivePart
            ? TryGetCollapsedGroupKeys(query, projectionItems, havingExpressions)
            : null;
        _collapseWindows = collapsedGroupKeys is not null;
        var distinctWindows = collapsedGroupKeys is null
            ? RenderDistinctWindows(
                query,
                projectionItems.Select(item => item.Item).Concat(query.Orders.Select(order => order.Expression)),
                whereExpressions)
            : (Joins: string.Empty, Columns: new Dictionary<FunctionSqlExpression, string>(ReferenceEqualityComparer.Instance));
        _distinctWindowColumns = distinctWindows.Columns;

        var select = exists
            ? "1"
            : projectionItems.Any()
                ? null
                : query.SqlSelect?.ToString();

        if (!exists && query is AggregateExpression aggregate && select is not null)
            select = RenderAggregateSelect(aggregate);

        if (select is null)
        {
            select = string.Join(
                string.Empty,
                projectionItems.Select((item, index) =>
                {
                    var separator = index == 0
                        ? string.Empty
                        : projectionItems[index - 1].Item is FieldExpression
                            && item.Item is FieldExpression
                            ? ", "
                            : ",\n";
                    return $"{separator}{RenderProjection(item, hasGroupedAggregate, recursivePart, query.Alias)}";
                }));
        }

        var takePrefix = includeTrailingClauses && query.IsTake
            ? dialect.RenderTakePrefix(query.Take!.Value)
            : string.Empty;
        if (takePrefix.Length != 0)
            select = takePrefix + select;

        var recursiveJoins = query.Joins
            .Select(join => new RecursiveJoin(
                join.JoinType.ToString(),
                RenderTable(join.Table),
                join.Conditions.Select(RenderExpression).ToArray()))
            .ToArray();
        var recursiveJoinRendering = recursivePart
            ? dialect.RenderRecursiveJoins(RenderTable(query), recursiveJoins)
            : new RecursiveJoinRendering(
                RenderTable(query) + string.Concat(recursiveJoins.Select(join =>
                    $"\n\t{join.JoinType} {join.Table} ON {string.Join(" AND ", join.Conditions)}")),
                []);
        IReadOnlyList<string> recursiveJoinConditions = recursivePart
            ? recursiveJoinRendering.AdditionalWhereConditions
            : [];
        var distinct = query.IsDistinct ? "DISTINCT " : string.Empty;
        var text = $"SELECT {distinct}{select}\nFROM {recursiveJoinRendering.FromClause}{distinctWindows.Joins}";

        var renderedWhereExpressions = recursiveJoinConditions
            .Concat(whereExpressions.Select(RenderExpression))
            .ToArray();
        if (renderedWhereExpressions.Length != 0)
        {
            text += "\nWHERE " + renderedWhereExpressions[0];

            foreach (var where in renderedWhereExpressions.Skip(1))
                text += "\n\tAND " + where;
        }

        if (collapsedGroupKeys is { Count: > 0 })
            text += "\nGROUP BY " + string.Join(", ", collapsedGroupKeys);

        if (hasGroupedAggregate)
        {
            var groupBy = query.GroupByExpressions
                .Select(expression => (Sql: RenderExpression(expression), Fields: Array.Empty<string>(), Alias: (string?)null))
                .Concat(projectionItems
                    .Where(item => !item.Item.ContainsGroupedAggregate())
                    .Select(item => (
                        Sql: RenderExpression(item.Item),
                        Fields: FindFieldExpressions(item.Item)
                            .Select(RenderExpression)
                            .Distinct(StringComparer.Ordinal)
                            .ToArray(),
                        Alias: (string?)item.Alias)))
                .Select(group => dialect.RenderGroupField(group.Sql, group.Fields, group.Alias))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (groupBy.Length > 0)
                text += "\nGROUP BY " + string.Join(", ", groupBy);
        }

        if (havingExpressions.Count != 0)
        {
            text += "\nHAVING " + RenderExpression(havingExpressions[0]);

            foreach (var having in havingExpressions.Skip(1))
                text += "\n\tAND " + RenderExpression(having);
        }

        if (includeTrailingClauses && query.Orders.Count != 0)
            text += "\nORDER BY " + string.Join(", ", query.Orders.Select(order => RenderOrder(order, query)));

        if (includeTrailingClauses)
            text += dialect.RenderPaging(
                query.Skip,
                takePrefix.Length != 0 ? null : query.Take,
                query.Orders.Count != 0);

        if (includeCtes)
            text = RenderCommonTableExpressions(query) + text;

        _recursiveSourceAlias = previousRecursiveSourceAlias;
        _distinctWindowColumns = previousDistinctWindowColumns;
        _collapseWindows = previousCollapseWindows;
        return text;
    }

    private bool TryRenderProjectionLayers(
        TableExpression query,
        bool includeCtes,
        out string renderedQuery)
    {
        var projectionItems = query.ProjectionItems.ToArray();
        var projectionByAlias = projectionItems.ToDictionary(
            item => item.Alias,
            StringComparer.OrdinalIgnoreCase);
        var declaredPosition = projectionItems
            .Select((item, position) => (item.Alias, position))
            .ToDictionary(entry => entry.Alias, entry => entry.position, StringComparer.OrdinalIgnoreCase);
        var levels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var visiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        int GetLevel(string alias)
        {
            if (!projectionByAlias.TryGetValue(alias, out var item))
                return 0;
            if (levels.TryGetValue(alias, out var level))
                return level;
            if (!visiting.Add(alias))
                throw new FormatException($"Projection aliases cannot contain a cycle involving [{alias}].");

            var dependencies = item.Item.ProjectionAliases().ToArray();
            level = dependencies.Length == 0
                ? 0
                : dependencies.Max(dependency => GetLevel(dependency)) + 1;
            visiting.Remove(alias);
            levels[alias] = level;
            return level;
        }

        foreach (var item in projectionItems)
            GetLevel(item.Alias);

        var aliasPredicates = query.SqlWhere
            .Concat(query.SqlHaving)
            .Where(expression => expression.ContainsProjectionAlias())
            .ToArray();
        var maxLevel = levels.Values.DefaultIfEmpty(0).Max();
        if (maxLevel == 0 && aliasPredicates.Length == 0)
        {
            renderedQuery = string.Empty;
            return false;
        }

        var baseWhere = query.SqlWhere
            .Where(expression => !expression.ContainsProjectionAlias())
            .ToArray();
        var baseHaving = query.SqlHaving
            .Where(expression => !expression.ContainsProjectionAlias())
            .ToArray();
        var baseItems = projectionItems
            .Where(item => levels[item.Alias] == 0)
            .ToArray();
        if (baseItems.Length == 0)
            throw new FormatException("Projection alias dependencies must have a non-alias base projection.");

        var previousAlias = (string?)null;
        var inner = RenderQueryCoreSingle(
            query,
            exists: false,
            includeCtes: false,
            recursivePart: false,
            projectionItemsOverride: baseItems,
            whereExpressionsOverride: baseWhere,
            havingExpressionsOverride: baseHaving,
            includeTrailingClauses: false);

        for (var level = 1; level <= maxLevel; level++)
        {
            var sourceAlias = $"q{level - 1}";
            var requiredByLaterLayers = projectionItems
                .Where(next => levels[next.Alias] > level)
                .SelectMany(next => next.Item.ProjectionAliases())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var availableItems = projectionItems
                .Where(item =>
                    levels[item.Alias] < level &&
                    (!item.IsHidden || requiredByLaterLayers.Contains(item.Alias)))
                .ToArray();
            var currentItems = projectionItems
                .Where(item => levels[item.Alias] == level)
                .ToArray();
            var hasCurrentAggregate = currentItems.Any(item => item.Item.ContainsGroupedAggregate());
            // Keep each layer's columns in declared projection order so the final column order matches the result mapping.
            var selectItems = availableItems
                .Select(item => (
                    Position: declaredPosition[item.Alias],
                    Sql: hasCurrentAggregate && item.Item.ContainsGroupedAggregate()
                        ? $"SUM({sourceAlias}.{dialect.QuoteIdentifier(item.Alias)}) {dialect.QuoteIdentifier(item.Alias)}"
                        : $"{sourceAlias}.{dialect.QuoteIdentifier(item.Alias)} {dialect.QuoteIdentifier(item.Alias)}"))
                .Concat(currentItems.Select(item => (
                    Position: declaredPosition[item.Alias],
                    Sql: RenderLayerProjection(item, sourceAlias))))
                .OrderBy(entry => entry.Position)
                .Select(entry => entry.Sql)
                .ToArray();

            inner = $"SELECT {string.Join(",\n", selectItems)}\n" +
                $"FROM (\n{Indent(inner)}\n) AS {sourceAlias}";
            var groupByItems = availableItems
                .Where(item => !item.Item.ContainsGroupedAggregate())
                .Select(item => $"{sourceAlias}.{dialect.QuoteIdentifier(item.Alias)}")
                .ToArray();
            if (groupByItems.Length != 0 && hasCurrentAggregate)
                inner += "\nGROUP BY " + string.Join(", ", groupByItems);
            previousAlias = sourceAlias;
        }

        var finalSourceAlias = previousAlias ?? "q0";
        var predicateAliases = aliasPredicates
            .SelectMany(expression => expression.ProjectionAliases())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (aliasPredicates.Length != 0)
        {
            var sourceAlias = $"q{maxLevel}";
            var selectItems = projectionItems
                .Where(item => !item.IsHidden || predicateAliases.Contains(item.Alias))
                .Select(item => $"{sourceAlias}.{dialect.QuoteIdentifier(item.Alias)} {dialect.QuoteIdentifier(item.Alias)}")
                .ToArray();
            _projectionSourceAlias = sourceAlias;
            try
            {
                inner = $"SELECT {string.Join(",\n", selectItems)}\n" +
                    $"FROM (\n{Indent(inner)}\n) AS {sourceAlias}\n" +
                    $"WHERE {string.Join("\n\tAND ", aliasPredicates.Select(RenderExpression))}";
            }
            finally
            {
                _projectionSourceAlias = null;
            }
            finalSourceAlias = sourceAlias;
        }

        if (query.IsTake)
        {
            var takePrefix = dialect.RenderTakePrefix(query.Take!.Value);
            if (takePrefix.Length != 0)
                inner = "SELECT " + takePrefix + inner["SELECT ".Length..];
        }

        if (query.Orders.Count != 0)
        {
            _projectionSourceAlias = finalSourceAlias;
            try
            {
                inner += "\nORDER BY " +
                    string.Join(", ", query.Orders.Select(order => RenderOrder(order, query)));
            }
            finally
            {
                _projectionSourceAlias = null;
            }
        }

        inner += dialect.RenderPaging(
            query.Skip,
            query.IsTake && dialect.RenderTakePrefix(query.Take!.Value).Length != 0
                ? null
                : query.Take,
            query.Orders.Count != 0);

        var hiddenItems = aliasPredicates.Length == 0
            ? Array.Empty<ProjectionItem>()
            : projectionItems
                .Where(item => item.IsHidden && predicateAliases.Contains(item.Alias))
                .ToArray();
        if (hiddenItems.Length != 0)
        {
            var outputAlias = $"q{maxLevel + 1}";
            var visibleItems = projectionItems
                .Where(item => !item.IsHidden)
                .Select(item =>
                    $"{outputAlias}.{dialect.QuoteIdentifier(item.Alias)} {dialect.QuoteIdentifier(item.Alias)}")
                .ToArray();
            inner = $"SELECT {string.Join(",\n", visibleItems)}\n" +
                $"FROM (\n{Indent(inner)}\n) AS {outputAlias}";
        }

        renderedQuery = includeCtes
            ? RenderCommonTableExpressions(query) + inner
            : inner;
        return true;
    }

    private string RenderCountWithProjectionLayers(
        AggregateExpression aggregate,
        bool includeCtes)
    {
        var countArgument = aggregate.FunctionExpression!.Arguments
            .OfType<FunctionSqlExpressionArgument>()
            .Select(argument => argument.Expression)
            .Single();
        var source = aggregate.Source.CloneForSubquery();
        source.EnsureDefaultProjection();
        const string countAlias = "__oquery_count_value";
        source.ProjectionItems = source.ProjectionItems
            .Append(new ProjectionItem(countArgument, countAlias))
            .ToArray();

        var sourceAlias = "count_source";
        var sourceSql = RenderQuery(source, includeCtes: false);
        var countSql = $"SELECT COUNT({sourceAlias}.{dialect.QuoteIdentifier(countAlias)})\n" +
            $"FROM (\n{Indent(sourceSql)}\n) AS {sourceAlias}";
        return includeCtes
            ? RenderCommonTableExpressions(aggregate) + countSql
            : countSql;
    }

    private string RenderLayerProjection(ProjectionItem item, string sourceAlias)
    {
        var previousAlias = _projectionSourceAlias;
        _projectionSourceAlias = sourceAlias;
        try
        {
            return RenderProjection(item);
        }
        finally
        {
            _projectionSourceAlias = previousAlias;
        }
    }

    private string RenderProjection(
        ProjectionItem item,
        bool hasGroupedAggregate = false,
        bool recursivePart = false,
        string? recursiveSourceAlias = null)
    {
        if (hasGroupedAggregate && item.Item is AggregateExpression { GroupWithQuery: true } aggregate)
            return $"{RenderAggregateSelect(aggregate)} {dialect.QuoteIdentifier(item.Alias)}";

        var projection = recursivePart &&
            recursiveSourceAlias is not null &&
            item.Item is FieldExpression { TableAlias.Length: 0 } field
            ? new FieldExpression(recursiveSourceAlias, field.MetaField)
            : item.Item;
        var expression = RenderExpression(projection);
        // EXISTS is a predicate, not a value, so select lists need it converted to a 0/1 column.
        if (projection is FunctionSqlExpression { Definition.RequiresContext: true })
            expression = $"CASE WHEN {expression} THEN 1 ELSE 0 END";
        if (recursivePart)
            expression = dialect.RenderRecursiveProjection(new(
                projection.Type,
                projection is FieldExpression,
                expression));
        if (projection is not FieldExpression and not FunctionSqlExpression)
            expression = $"({expression})";

        return $"{expression} {dialect.QuoteIdentifier(item.Alias)}";
    }

    private string RenderTable(TableExpression table)
    {
        if (table is GroupedAggregateTableExpression grouped)
        {
            var previousEntities = _entities;
            _entities = GetEntities(grouped.Source, previousEntities);
            try
            {
                var keySql = grouped.Keys
                    .Select(key => $"{RenderField(new FieldExpression(grouped.Source.Alias, key))} {dialect.QuoteIdentifier(key.Name)}");
                var aggregateSql = grouped.Aggregates
                    .Select(aggregate =>
                        $"{RenderExpression(aggregate.Function)} {dialect.QuoteIdentifier(aggregate.Alias)}");
                var selectSql = string.Join(", ", keySql.Concat(aggregateSql));
                var groupSql = string.Join(", ", grouped.Keys.Select(key =>
                    RenderField(new FieldExpression(grouped.Source.Alias, key))));
                var sourceSql = RenderTable(grouped.Source) +
                    string.Concat(grouped.Source.Joins.Select(join =>
                        $"\n\t{join.JoinType} {RenderTable(join.Table)} ON {string.Join(" AND ", join.Conditions.Select(RenderExpression))}"));
                if (grouped.Source.SqlWhere.Count > 0)
                    sourceSql += "\nWHERE " + string.Join(" AND ", grouped.Source.SqlWhere.Select(RenderExpression));

                return $"(\nSELECT {selectSql}\nFROM {sourceSql}\nGROUP BY {groupSql}\n) {grouped.Alias}";
            }
            finally
            {
                _entities = previousEntities;
            }
        }

        var tableName = table is CteTableExpression cte
            ? dialect.RenderCteIdentifier(cte.Name)
            : table.CommonTableExpressionName is { } cteName
                ? dialect.RenderCteIdentifier(cteName)
                : dialect.RenderTable((Entity)table.Entity);
        return $"{tableName} {table.Alias}";
    }

    private string RenderCommonTableExpressions(TableExpression query)
    {
        if (query.CommonTableExpressions.Count == 0)
            return string.Empty;
        if (query.CommonTableExpressions.Any(cte => cte is RecursiveCommonTableExpression) &&
            !dialect.SupportsRecursiveCte)
            throw new NotSupportedException("The selected SQL dialect does not support recursive CTEs.");

        return $"WITH{(query.CommonTableExpressions.Any(cte => cte is RecursiveCommonTableExpression)
                && dialect.RequiresRecursiveCteKeyword
                ? " RECURSIVE"
                : string.Empty)} \n" +
            string.Join(",\n", query.CommonTableExpressions.Select(RenderCommonTableExpression)) + "\n";
    }

    private string RenderCommonTableExpression(CommonTableExpression cte)
        => cte switch
        {
            StandardCommonTableExpression standard =>
                $"{dialect.RenderCteIdentifier(standard.Name)} AS (\n{Indent(RenderQuery(standard.Query))}\n)",
            RecursiveCommonTableExpression recursive =>
                $"{dialect.RenderCteIdentifier(recursive.Name)} " +
                $"({string.Join(", ", recursive.Columns.Select(dialect.QuoteIdentifier))}) AS (\n" +
                $"{Indent(RenderQuery(recursive.Anchor, recursivePart: true))}\nUNION ALL\n" +
                $"{Indent(RenderQuery(recursive.Recursive, recursivePart: true))}\n)",
            _ => throw new ArgumentOutOfRangeException(nameof(cte))
        };

    private static string Indent(string text)
        => string.Join("\n", text.Split('\n').Select(line => "\t" + line));

    private string RenderOrder(OrderExpression order, TableExpression query)
    {
        var expression = order.ProjectionAlias is not null
            ? dialect.RenderOrderField(
                RenderExpression(order.Expression),
                FindFirstFieldExpression(order.Expression) is { } field
                    ? RenderExpression(field)
                    : null,
                order.ProjectionAlias,
                query.ProjectionItems
                    .Select((item, index) => (item, index))
                    .First(pair => string.Equals(pair.item.Alias, order.ProjectionAlias, StringComparison.OrdinalIgnoreCase))
                    .index + 1)
            : order.Expression is ProjectionAliasExpression alias && _projectionSourceAlias is not null
                ? dialect.QuoteIdentifier(alias.Alias)
            : order.Expression is AggregateExpression { GroupWithQuery: true } aggregate
                ? RenderAggregateSelect(aggregate)
                : RenderExpression(order.Expression);

        return dialect.RenderOrder(expression, order.Descending);
    }

    // COUNT(DISTINCT x) OVER (PARTITION BY p) is rejected by most engines, so each distinct window becomes a LEFT JOIN
    // to a derived table that repeats the query's FROM and WHERE, groups by the partition, and joins back on it.
    private (string Joins, Dictionary<FunctionSqlExpression, string> Columns) RenderDistinctWindows(
        TableExpression query,
        IEnumerable<SqlExpression> expressions,
        IReadOnlyList<SqlExpression> whereExpressions)
    {
        var windows = expressions.SelectMany(FindDistinctWindows)
            .Distinct<FunctionSqlExpression>(ReferenceEqualityComparer.Instance)
            .ToArray();
        var columns = new Dictionary<FunctionSqlExpression, string>(ReferenceEqualityComparer.Instance);
        if (windows.Length == 0)
            return (string.Empty, columns);

        var joins = new StringBuilder();
        var whereSql = whereExpressions.Count == 0
            ? string.Empty
            : "\nWHERE " + string.Join("\n\tAND ", whereExpressions.Select(RenderExpression));

        // Windows whose partition keys render identically share one derived table, with one aggregate column each.
        var groups = windows
            .Select(window => (Window: window, Partitions: window.Arguments.Skip(1)
                .OfType<FunctionSqlExpressionArgument>()
                .Select(argument => RenderExpression(argument.Expression))
                .ToArray()))
            .GroupBy(entry => string.Join("\u0001", entry.Partitions), StringComparer.Ordinal)
            .ToArray();

        for (var groupIndex = 0; groupIndex < groups.Length; groupIndex++)
        {
            var group = groups[groupIndex].ToArray();
            var partitions = group[0].Partitions;
            var alias = dialect.QuoteIdentifier($"__dw{groupIndex}");
            var keyColumns = partitions.Select((_, index) => dialect.QuoteIdentifier($"k{index}")).ToArray();
            var keySelect = string.Concat(partitions.Select((partition, index) => $"{partition} {keyColumns[index]}, "));
            var aggregates = group.Select((entry, index) =>
            {
                var value = RenderExpression(((FunctionSqlExpressionArgument)entry.Window.Arguments[0]!).Expression);
                var valueColumn = dialect.QuoteIdentifier($"v{index}");
                columns[entry.Window] = $"{alias}.{valueColumn}";
                return $"{entry.Window.Definition.WindowOf!.ToUpperInvariant()}(DISTINCT {value}) {valueColumn}";
            });
            var groupBy = partitions.Length == 0 ? string.Empty : $"\nGROUP BY {string.Join(", ", partitions)}";
            var condition = partitions.Length == 0
                ? "1 = 1"
                : string.Join(" AND ", partitions.Select((partition, index) =>
                    $"({alias}.{keyColumns[index]} = {partition} OR ({alias}.{keyColumns[index]} IS NULL AND {partition} IS NULL))"));

            var derived = $"SELECT {keySelect}{string.Join(", ", aggregates)}\nFROM {RenderContextSource(query)}{whereSql}{groupBy}";
            joins.Append($"\n\tLEFT JOIN (\n{derived}\n) {alias} ON {condition}");
        }

        return (joins.ToString(), columns);
    }

    // Returns the partition keys when every window shares them and every projection is built only from those keys,
    // window aggregates over them, and ordinary functions or arithmetic. Otherwise the query keeps window semantics.
    private IReadOnlyList<string>? TryGetCollapsedGroupKeys(
        TableExpression query,
        IReadOnlyList<ProjectionItem> projectionItems,
        IReadOnlyList<SqlExpression> havingExpressions)
    {
        if (!query.IsDistinct || havingExpressions.Count != 0)
            return null;

        var projections = projectionItems.Select(item => item.Item).ToArray();
        var windows = projections.Concat(query.Orders.Select(order => order.Expression))
            .SelectMany(FindWindowFunctions)
            .ToArray();
        if (windows.Length == 0)
            return null;

        var partitions = GetWindowPartitions(windows[0]);
        if (partitions is null)
            return null;
        var keys = partitions.Select(RenderExpression).ToArray();
        if (windows.Any(window =>
            GetWindowPartitions(window) is not { } windowPartitions ||
            !windowPartitions.Select(RenderExpression).SequenceEqual(keys, StringComparer.Ordinal)))
            return null;

        if (!projections.All(expression => IsCollapsible(expression, keys)))
            return null;
        if (!query.Orders.All(order => order.Expression is ProjectionAliasExpression ||
            IsCollapsible(order.Expression, keys)))
            return null;

        return keys;
    }

    private IEnumerable<SqlExpression>? GetWindowPartitions(FunctionSqlExpression window)
    {
        if (window.Arguments.Count == 0 || window.Arguments[0] is not FunctionSqlExpressionArgument)
            return null;
        return window.Arguments.Skip(1)
            .OfType<FunctionSqlExpressionArgument>()
            .Select(argument => argument.Expression)
            .ToArray();
    }

    private bool IsCollapsible(SqlExpression expression, IReadOnlyList<string> keys)
        => expression switch
        {
            FieldExpression field => keys.Contains(RenderExpression(field), StringComparer.Ordinal),
            ValueExpression or RawSqlExpression => true,
            BinarySqlExpression binary => IsCollapsible(binary.Left, keys) && IsCollapsible(binary.Right, keys),
            ProjectionExpression projection => IsCollapsible(projection.Expression, keys),
            FunctionSqlExpression { Definition.WindowOf: not null } window =>
                GetWindowPartitions(window) is { } partitions &&
                partitions.Select(RenderExpression).SequenceEqual(keys, StringComparer.Ordinal),
            FunctionSqlExpression function when !BuiltinSqlFunctions.IsAggregate(function.Definition.Name) =>
                function.Arguments.All(argument => argument switch
                {
                    FunctionSqlExpressionArgument child => IsCollapsible(child.Expression, keys),
                    FunctionSqlTokenArgument or null => true,
                    _ => false
                }),
            _ => false
        };

    private string RenderCollapsedWindow(FunctionSqlExpression window)
    {
        var value = RenderExpression(((FunctionSqlExpressionArgument)window.Arguments[0]!).Expression);
        return $"{window.Definition.WindowOf!.ToUpperInvariant()}({(window.IsDistinct ? "DISTINCT " : string.Empty)}{value})";
    }

    private static IEnumerable<FunctionSqlExpression> FindWindowFunctions(SqlExpression expression)
        => expression switch
        {
            FunctionSqlExpression { Definition.WindowOf: not null } window => [window],
            FunctionSqlExpression function => function.Arguments
                .OfType<FunctionSqlExpressionArgument>()
                .SelectMany(argument => FindWindowFunctions(argument.Expression)),
            BinarySqlExpression binary => FindWindowFunctions(binary.Left)
                .Concat(FindWindowFunctions(binary.Right)),
            ProjectionExpression projection => FindWindowFunctions(projection.Expression),
            _ => []
        };

    private static IEnumerable<FunctionSqlExpression> FindDistinctWindows(SqlExpression expression)
        => expression switch
        {
            FunctionSqlExpression { IsDistinct: true, Definition.WindowOf: not null } window => [window],
            FunctionSqlExpression function => function.Arguments
                .OfType<FunctionSqlExpressionArgument>()
                .SelectMany(argument => FindDistinctWindows(argument.Expression)),
            BinarySqlExpression binary => FindDistinctWindows(binary.Left)
                .Concat(FindDistinctWindows(binary.Right)),
            ProjectionExpression projection => FindDistinctWindows(projection.Expression),
            _ => []
        };

    private static FieldExpression? FindFirstFieldExpression(SqlExpression expression)
        => expression switch
        {
            FieldExpression field => field,
            FunctionSqlExpression function => function.Arguments
                .OfType<FunctionSqlExpressionArgument>()
                .Select(argument => FindFirstFieldExpression(argument.Expression))
                .FirstOrDefault(field => field is not null),
            BinarySqlExpression binary => FindFirstFieldExpression(binary.Left)
                ?? FindFirstFieldExpression(binary.Right),
            ProjectionExpression projection => FindFirstFieldExpression(projection.Expression),
            _ => null
        };

    private static IEnumerable<FieldExpression> FindFieldExpressions(SqlExpression expression)
        => expression switch
        {
            FieldExpression field => [field],
            FunctionSqlExpression function => function.Arguments
                .OfType<FunctionSqlExpressionArgument>()
                .SelectMany(argument => FindFieldExpressions(argument.Expression)),
            BinarySqlExpression binary => FindFieldExpressions(binary.Left)
                .Concat(FindFieldExpressions(binary.Right)),
            ProjectionExpression projection => FindFieldExpressions(projection.Expression),
            _ => []
        };

    private string RenderExpression(SqlExpression expression)
        => expression switch
        {
            FieldExpression field => RenderField(field),

            RawSqlExpression raw => raw.Sql,

            ValueExpression value => RenderValue(value.Value),

            BinarySqlExpression binary => RenderBinaryExpression(binary),

            TemplateCompareSqlExpression compare => RenderTemplateComparison(compare),

            RangePredicateExpression range =>
                $"({RenderExpression(range.Left)} {range.Operator} {RenderExpression(range.Lower)} AND {RenderExpression(range.Upper)})",

            SetPredicateExpression set =>
                $"({RenderExpression(set.Left)} {set.Operator} ({string.Join(", ", set.Values.Select(RenderExpression))}))",

            PredicateExpression predicate => predicate.Right is null
                ? predicate.Operator is "IS NULL" or "IS NOT NULL"
                    ? $"({RenderExpression(predicate.Left)} {predicate.Operator})"
                    : RenderExpression(predicate.Left)
                : $"({RenderExpression(predicate.Left)} {predicate.Operator} {RenderExpression(predicate.Right)})",

            ProjectionExpression projection => $"{(projection.Parenthesize ? "(" : "")}{RenderExpression(projection.Expression)}{(projection.Parenthesize ? ")" : "")} {dialect.QuoteIdentifier(projection.Alias)}",

            ProjectionAliasExpression alias => _projectionSourceAlias is null
                ? dialect.QuoteIdentifier(alias.Alias)
                : $"{_projectionSourceAlias}.{dialect.QuoteIdentifier(alias.Alias)}",

            SubqueryExpression subquery => $"({RenderQuery(subquery.Query)})",

            AggregateExpression { GroupedJoinValue: not null } aggregate =>
                $"{(aggregate.GroupedJoinCount ? "COALESCE(" : string.Empty)}{RenderExpression(aggregate.GroupedJoinValue!)}{(aggregate.GroupedJoinCount ? ", 0)" : string.Empty)}",

            AggregateExpression aggregate => aggregate.GroupWithQuery
                ? RenderAggregateSelect(aggregate)
                : $"({RenderAggregate(aggregate)})",

            FunctionSqlExpression function when _collapseWindows && function.Definition.WindowOf is not null =>
                RenderCollapsedWindow(function),
            FunctionSqlExpression function when _distinctWindowColumns is { } windowColumns &&
                windowColumns.TryGetValue(function, out var windowColumn) =>
                windowColumn,
            FunctionSqlExpression function =>
                RenderFunction(function),

            _ => throw new NotSupportedException($"Unsupported SQL expression {expression.GetType().Name}")
        };

    private string RenderBinaryExpression(BinarySqlExpression binary)
    {
        var left = RenderExpression(binary.Left);
        var right = RenderExpression(binary.Right);
        var value = binary.StringConcat
            ? dialect.RenderStringConcatenation(left, right)
            : dialect.RenderArithmetic(left, binary.Operator, right);
        return $"({value})";
    }

    private string RenderField(FieldExpression field)
    {
        var tableAlias = _projectionSourceAlias ??
            (field.TableAlias.Length == 0 ? _recursiveSourceAlias : field.TableAlias);
        if (tableAlias is not null &&
            !string.Equals(tableAlias, _projectionSourceAlias, StringComparison.OrdinalIgnoreCase) &&
            !_entities.TryGetValue(tableAlias, out var entity))
            throw new InvalidOperationException(
                $"The query field alias [{tableAlias}] could not be resolved during SQL generation.");

        if (field.MetaField.IsRawSql)
        {
            var rawSql = field.MetaField.DbColumn ?? field.MetaField.Name;
            return tableAlias is null
                ? $"({rawSql})"
                : $"({rawSql.Replace("@", tableAlias + ".")})";
        }

        var dbColumn = field.MetaField.DbColumn ?? field.MetaField.Name;
        return tableAlias is null
            ? $"({dbColumn})"
            : $"{tableAlias}.{dialect.QuoteIdentifier(dbColumn)}";
    }

    private static Dictionary<string, IEntity> GetEntities(
        TableExpression table,
        IReadOnlyDictionary<string, IEntity> inheritedEntities)
    {
        var entities = new Dictionary<string, IEntity>(
            inheritedEntities,
            StringComparer.OrdinalIgnoreCase)
        {
            [table.Alias] = table.Entity
        };
        AddRelatedEntities(table, entities, new HashSet<TableExpression>());
        return entities;
    }

    private static void AddRelatedEntities(
        TableExpression table,
        IDictionary<string, IEntity> entities,
        ISet<TableExpression> visited)
    {
        if (!visited.Add(table))
            return;

        foreach (var joinedTable in table.JoinedTables.Values)
        {
            entities[joinedTable.Alias] = joinedTable.Entity;
            AddRelatedEntities(joinedTable, entities, visited);
        }

        foreach (var join in table.Joins)
        {
            entities[join.Table.Alias] = join.Table.Entity;
            AddRelatedEntities(join.Table, entities, visited);
        }
    }

    private string RenderTemplateComparison(TemplateCompareSqlExpression compare)
        => "(" + compare.Template
            .Replace("{left}", RenderExpression(compare.Left), StringComparison.Ordinal)
            .Replace("{value}", RenderExpression(compare.Right), StringComparison.Ordinal) + ")";

    private string RenderFunction(FunctionSqlExpression function)
    {
        if (function.ContextTable is null)
            return RenderFunctionCore(function, contextSql: null, joinedConditionsSql: null);

        var previousEntities = _entities;
        _entities = GetEntities(function.ContextTable, previousEntities);
        try
        {
            var contextSql = RenderContextSource(function.ContextTable);
            var joinedConditionsSql = function.JoinConditions.Count == 0
                ? null
                : string.Join(" AND ", function.JoinConditions.Select(RenderExpression));
            return RenderFunctionCore(function, contextSql, joinedConditionsSql);
        }
        finally
        {
            _entities = previousEntities;
        }
    }

    private string RenderContextSource(TableExpression table)
        => RenderTable(table) + string.Concat(table.Joins.Select(join =>
            $"\n\t{join.JoinType} {RenderTable(join.Table)} ON {string.Join(" AND ", join.Conditions.Select(RenderExpression))}"));

    private static bool IsOmittedToken(
        SqlFunctionDefintion definition,
        IReadOnlyList<string?> arguments,
        string? joinedConditionsSql,
        string token)
    {
        if (token == "@JoinedConditions")
            return joinedConditionsSql is null;

        var argumentIndex = ResolveArgumentIndex(definition, token[1..^1]);
        return arguments[argumentIndex - 1] is null;
    }

    private static int ResolveArgumentIndex(SqlFunctionDefintion definition, string placeholder)
        => int.TryParse(placeholder, out var numericIndex)
            ? numericIndex
            : definition.Arguments
                .Select((argument, argumentIndex) => (argument, argumentIndex))
                .First(pair => string.Equals(placeholder, pair.argument.Name, StringComparison.OrdinalIgnoreCase))
                .argumentIndex + 1;

    private string RenderFunctionCore(
        FunctionSqlExpression function,
        string? contextSql,
        string? joinedConditionsSql)
    {
        var arguments = function.Arguments
            .Select(argument => argument switch
            {
                FunctionSqlExpressionArgument expression => RenderExpression(expression.Expression),
                FunctionSqlTokenArgument token => token.Token,
                null => null,
                _ => throw new NotSupportedException(
                    $"Unsupported function argument type [{argument.GetType().Name}].")
            })
            .ToArray();
        // Extra partition keys of a window function share its single PARTITION BY placeholder.
        if (function.Definition.WindowOf is not null && arguments.Length > function.Definition.Arguments.Count)
            arguments = [arguments[0], string.Join(", ", arguments.Skip(1))];
        if (function.Arguments.Count == 2 &&
            function.Arguments[1] is FunctionSqlTokenArgument { Token: "*" } &&
            TryGetAggregateOverName(function.Definition.Name, out var aggregateName))
            return $"{aggregateName}({arguments[0]}) OVER ()";

        var template = function.Definition.GetSqlTemplate(
            dialect.Key,
            contextSql,
            joinedConditionsSql,
            token => IsOmittedToken(function.Definition, arguments, joinedConditionsSql, token));
        if (function.IsDistinct)
        {
            var openParenthesis = template.IndexOf('(');
            if (openParenthesis < 0)
                throw new FormatException($"Distinct function [{function.Definition.Name}] has no argument list.");
            template = template.Insert(openParenthesis + 1, "DISTINCT ");
        }
        var sql = new StringBuilder(template.Length);

        for (var index = 0; index < template.Length; index++)
        {
            if (template[index] != '{')
            {
                sql.Append(template[index]);
                continue;
            }

            var close = template.IndexOf('}', index + 1);
            var placeholder = template.Substring(index + 1, close - index - 1);
            var argumentIndex = ResolveArgumentIndex(function.Definition, placeholder);
            sql.Append(arguments[argumentIndex - 1]
                ?? throw new FormatException(
                    $"SQL template for function [{function.Definition.Name}] references an omitted argument."));
            index = close;
        }

        return sql.ToString();
    }

    private static bool TryGetAggregateOverName(string functionName, out string aggregateName)
    {
        aggregateName = functionName.ToUpperInvariant() switch
        {
            "COUNTOVER" => "COUNT",
            "SUMOVER" => "SUM",
            "AVERAGEOVER" => "AVG",
            "MAXOVER" => "MAX",
            "MINOVER" => "MIN",
            _ => string.Empty
        };
        return aggregateName.Length > 0;
    }

    private string RenderAggregate(AggregateExpression aggregate)
    {
        aggregate.EnsureDefaultProjection();

        return RenderQuery(aggregate);
    }

    private string RenderAggregateSelect(AggregateExpression aggregate)
    {
        if (aggregate.FunctionExpression is not null)
            return RenderExpression(aggregate.FunctionExpression);

        var sql = aggregate.SelectSql;
        var result = new StringBuilder(sql.Length);

        for (var index = 0; index < sql.Length; index++)
        {
            if (sql[index] != '@')
            {
                result.Append(sql[index]);
                continue;
            }

            var fieldStart = index + 1;
            var fieldEnd = fieldStart;
            while (fieldEnd < sql.Length &&
                (char.IsLetterOrDigit(sql[fieldEnd]) || sql[fieldEnd] == '_'))
                fieldEnd++;

            if (fieldEnd == fieldStart)
            {
                result.Append('@');
                continue;
            }

            result.Append(aggregate.Alias)
                .Append('.')
                .Append(dialect.QuoteIdentifier(sql[fieldStart..fieldEnd]));
            index = fieldEnd - 1;
        }

        return result.ToString();
    }

    private string RenderValue(object? value)
        => value is null ? "NULL" :
            value is string s && !s.StartsWith("@", StringComparison.Ordinal) &&
                !(s.Length >= 2 && s[0] == '\'' && s[^1] == '\'') &&
                !decimal.TryParse(s, System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.InvariantCulture, out _)
                ? dialect.RenderStringLiteral(s) : value.ToString()!;
}
