using OQuery.Compilation;
using OQuery.Compilation.Models;
using OQuery.Operations.Common;
using System.Data;
using System.Globalization;

namespace OQuery.Operations.Modify;

/// <summary>
/// Runs an Insert statement in one transaction. Root fields are stored as given. A field path with one lookup
/// relation hop (for example <c>Manager.Name</c>) is resolved to the key of the single related row that matches,
/// and that key is stored in the relation's foreign-key column. Rows are written in multi-row INSERT statements,
/// and the generated keys of the root entity are returned in row order.
/// </summary>
internal sealed class InsertOperation(
    IMetadataProvider metaProvider,
    IFunctionProvider functionProvider,
    ISqlDialect sqlDialect,
    IDbConnection dbConnection)
{
    // One parameter per cell keeps a statement under the smallest parameter limit we target (SQLite builds before 3.32 allow 999).
    private const int MaxParametersPerStatement = 900;
    // SQL Server accepts at most 1000 rows in one VALUES list.
    private const int MaxRowsPerStatement = 1000;
    // Lookups stop reading at two rows: a second match is already an error.
    private const int MaxLookupRowsRead = 2;

    private sealed record InsertPlan(
        List<string> Columns,
        List<(int FieldIndex, int Target)> Direct,
        List<LookupPlan> Lookups);

    // Targets are indexes into the insert columns that receive RefKeyColumns of the matched row, in order.
    private sealed record LookupPlan(
        string Label,
        Entity RefEntity,
        IReadOnlyList<(string Column, int FieldIndex)> Matches,
        IReadOnlyList<string> RefKeyColumns,
        IReadOnlyList<int> Targets);

    public InsertResult Execute(InsertStatement statement)
    {
        if (!sqlDialect.SupportsInsert)
            throw new NotSupportedException("The selected SQL dialect does not support Insert.");
        if (statement.Fields.Count == 0)
            throw new ArgumentException("Insert requires at least one field.", nameof(statement));
        if (statement.Values.Count == 0)
            throw new ArgumentException("Insert requires at least one row.", nameof(statement));
        if (statement.Values.Any(row => row.Length != statement.Fields.Count))
            throw new ArgumentException("Every Insert row needs one value per field.", nameof(statement));

        var root = (Entity)metaProvider.GetEntity(statement.Entity);
        var keyFields = OperationTarget.ResolveKeyFields(metaProvider, root);
        var plan = Plan(root, statement.Fields);

        if (dbConnection.State != ConnectionState.Open)
            dbConnection.Open();

        // Without Commit the transaction rolls back on dispose, so a failed lookup or insert writes nothing.
        using var transaction = dbConnection.BeginTransaction();
        var rows = ResolveRows(plan, statement.Values, transaction);
        var keys = WriteRows(root, plan, rows, keyFields, transaction);
        transaction.Commit();
        return new InsertResult(keys);
    }

    private InsertPlan Plan(Entity root, IReadOnlyList<string> fieldPaths)
    {
        var columns = new List<string>();
        var direct = new List<(int FieldIndex, int Target)>();
        var lookupFields = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < fieldPaths.Count; index++)
        {
            var parts = fieldPaths[index].Split('.');
            switch (parts.Length)
            {
                case 1:
                    direct.Add((index, AddColumn(columns, ColumnName(metaProvider.GetField(root, parts[0])))));
                    break;
                case 2:
                    if (!lookupFields.TryGetValue(parts[0], out var group))
                        lookupFields[parts[0]] = group = [];
                    group.Add(index);
                    break;
                default:
                    throw new NotSupportedException(
                        $"Insert supports root fields or one relation hop; '{fieldPaths[index]}' is deeper.");
            }
        }

        var lookups = lookupFields
            .Select(pair => PlanLookup(root, pair.Key, pair.Value, fieldPaths, columns))
            .ToList();
        return new InsertPlan(columns, direct, lookups);
    }

    private LookupPlan PlanLookup(
        Entity root,
        string relationName,
        List<int> fieldIndexes,
        IReadOnlyList<string> fieldPaths,
        List<string> columns)
    {
        var relation = root.GetRelation(relationName);
        if (relation.Type != RelationType.Lookup)
            throw new NotSupportedException(
                $"Insert can only resolve lookup relations; '{relationName}' is a collection relation.");

        var refEntity = (Entity)metaProvider.GetEntity(relation.RefEntity);
        var matches = fieldIndexes
            .Select(index => (
                Column: ColumnName(metaProvider.GetField(refEntity, FieldName(fieldPaths[index]))),
                FieldIndex: index))
            .ToArray();
        var targets = relation.RefKeys.Select(key => AddColumn(columns, key.DbColumn)).ToArray();
        var label = string.Join(", ", fieldIndexes.Select(index => fieldPaths[index]));

        return new LookupPlan(
            label,
            refEntity,
            matches,
            relation.RefKeys.Select(key => key.RefDbColumn).ToArray(),
            targets);
    }

    // Each distinct set of lookup values is resolved once, so repeated manager names cost one query.
    private List<object?[]> ResolveRows(InsertPlan plan, IReadOnlyList<object[]> values, IDbTransaction transaction)
    {
        var caches = plan.Lookups.Select(_ => new Dictionary<string, object?[]>(StringComparer.Ordinal)).ToArray();
        var rows = new List<object?[]>(values.Count);

        foreach (var row in values)
        {
            var cells = new object?[plan.Columns.Count];
            foreach (var (fieldIndex, target) in plan.Direct)
                cells[target] = row[fieldIndex];

            for (var index = 0; index < plan.Lookups.Count; index++)
            {
                var lookup = plan.Lookups[index];
                var matchValues = lookup.Matches.Select(match => (object?)row[match.FieldIndex]).ToArray();
                var cacheKey = CacheKey(matchValues);
                if (!caches[index].TryGetValue(cacheKey, out var keys))
                {
                    keys = FindKeys(lookup, matchValues, transaction);
                    caches[index][cacheKey] = keys;
                }

                for (var position = 0; position < lookup.Targets.Count; position++)
                    cells[lookup.Targets[position]] = keys[position];
            }

            rows.Add(cells);
        }

        return rows;
    }

    private object?[] FindKeys(LookupPlan lookup, object?[] matchValues, IDbTransaction transaction)
    {
        var resolver = NewResolver();
        var conditions = lookup.Matches.Select((match, index) =>
            $"{sqlDialect.QuoteIdentifier(match.Column)} = {resolver.AddDbParameter(matchValues[index], forceParameter: true)}");
        var selected = string.Join(", ", lookup.RefKeyColumns.Select(sqlDialect.QuoteIdentifier));
        var sql = $"SELECT {selected}\nFROM {sqlDialect.RenderTable(lookup.RefEntity)}\nWHERE {string.Join(" AND ", conditions)}";
        sqlDialect.ValidateSqlStatement(sql);

        using var command = DbCommandFactory.Create(dbConnection, sqlDialect, sql, resolver.DbParameters);
        command.Transaction = transaction;
        using var reader = command.ExecuteReader();
        var matches = new List<object?[]>();
        while (matches.Count < MaxLookupRowsRead && reader.Read())
            matches.Add(ReadRecord(reader));

        if (matches.Count == 1)
            return matches[0];

        throw new InvalidOperationException(
            $"Insert cannot resolve [{lookup.Label}] = {DescribeValues(matchValues)}: " +
            $"{(matches.Count == 0 ? "no" : "more than one")} '{lookup.RefEntity.Name}' row matches. " +
            "The values must identify exactly one row.");
    }

    private List<Dictionary<string, object>> WriteRows(
        Entity root,
        InsertPlan plan,
        List<object?[]> rows,
        IReadOnlyList<string> keyFields,
        IDbTransaction transaction)
    {
        var table = sqlDialect.RenderTable(root);
        var columns = plan.Columns.Select(sqlDialect.QuoteIdentifier).ToArray();
        var keyColumns = keyFields
            .Select(name => sqlDialect.QuoteIdentifier(ColumnName(metaProvider.GetField(root, name))))
            .ToArray();
        var rowsPerStatement = Math.Min(MaxRowsPerStatement, Math.Max(1, MaxParametersPerStatement / columns.Length));
        var keys = new List<Dictionary<string, object>>(rows.Count);

        for (var start = 0; start < rows.Count; start += rowsPerStatement)
        {
            var chunk = rows.GetRange(start, Math.Min(rowsPerStatement, rows.Count - start));
            var resolver = NewResolver();
            var valueRows = chunk
                .Select(row => (IReadOnlyList<string>)row
                    .Select(cell => resolver.AddDbParameter(cell, forceParameter: true))
                    .ToArray())
                .ToArray();
            var sql = sqlDialect.RenderInsert(new InsertParts(table, columns, valueRows, keyColumns));

            using var command = DbCommandFactory.Create(dbConnection, sqlDialect, sql, resolver.DbParameters);
            command.Transaction = transaction;
            using var reader = command.ExecuteReader();
            var returned = 0;
            while (reader.Read())
            {
                keys.Add(ReadKey(reader, keyFields));
                returned++;
            }

            if (returned != valueRows.Length)
                throw new InvalidOperationException(
                    $"Insert wrote {valueRows.Length} rows but the database returned {returned} keys.");
        }

        return keys;
    }

    private QueryCompilationResolver NewResolver()
        => new(metaProvider, functionProvider, sqlDialect, new CompilationState());

    private static int AddColumn(List<string> columns, string column)
    {
        if (columns.Any(existing => string.Equals(existing, column, StringComparison.OrdinalIgnoreCase)))
            throw new FormatException($"Insert assigns [{column}] more than once.");

        columns.Add(column);
        return columns.Count - 1;
    }

    private static Dictionary<string, object> ReadKey(IDataRecord reader, IReadOnlyList<string> keyFields)
    {
        var key = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < keyFields.Count; index++)
            key[keyFields[index]] = reader.GetValue(index);
        return key;
    }

    private static object?[] ReadRecord(IDataRecord reader)
        => Enumerable.Range(0, reader.FieldCount)
            .Select(index => reader.IsDBNull(index) ? null : reader.GetValue(index))
            .ToArray();

    private static string CacheKey(object?[] values)
        => string.Join("\u001F", values.Select(value => value is null
            ? "\u0000null"
            : $"{value.GetType().Name}:{Convert.ToString(value, CultureInfo.InvariantCulture)}"));

    private static string DescribeValues(object?[] values)
        => string.Join(", ", values.Select(value => value is null
            ? "null"
            : value is string text ? $"'{text}'" : Convert.ToString(value, CultureInfo.InvariantCulture)));

    private static string FieldName(string path)
        => path[(path.IndexOf('.') + 1)..];

    private static string ColumnName(Field field)
        => field.DbColumn ?? field.Name;
}
