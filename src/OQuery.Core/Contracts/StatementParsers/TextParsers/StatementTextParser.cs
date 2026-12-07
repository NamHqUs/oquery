using OQuery.QueryBuilderDto.Parsers;

namespace OQuery.QueryDefinitions.Parsers;

public static class QueryDefinitionOQueryParser
{
    /// <summary>A parsed OQuery text: a query, an Update, a Delete, or an Insert statement, depending on the selected block's clause.</summary>
    public sealed record OQueryText(QueryStatement? Query, UpdateStatement? Update, DeleteStatement? Delete = null, InsertStatement? Insert = null);

    // The clauses of one block that change rows. A block has at most one of them.
    private sealed record WriteClauses(Dictionary<string, object?>? Update, DeleteClause? Delete, InsertClause? Insert);

    private sealed record DeleteClause(bool Confirm, bool Cascade);

    // The header of an Insert block lists the fields; each Insert line is one row of values in that order.
    private sealed record InsertClause(List<string> Fields, List<object[]> Rows);

    public static QueryStatement Parse(string text)
        => WithoutWrite(ParseWhole(text));

    public static QueryStatement Parse(string text, string contextName)
        => WithoutWrite(ParseContext(text, contextName));

    public static OQueryText ParseText(string text, string? contextName = null)
    {
        var (statement, writes) = contextName is null
            ? ParseWhole(text)
            : ParseContext(text, contextName);
        if (writes.Delete is not null)
            return new OQueryText(null, null, ToDeleteStatement(statement, writes.Delete));
        if (writes.Insert is not null)
            return new OQueryText(null, null, null, ToInsertStatement(statement, writes.Insert));
        return writes.Update is null
            ? new OQueryText(statement, null)
            : new OQueryText(null, ToUpdateStatement(statement, writes.Update));
    }

    public static UpdateStatement ParseUpdate(string text, string? contextName = null)
        => ParseText(text, contextName).Update
            ?? throw new FormatException("The OQuery text has no Update clause.");

    public static DeleteStatement ParseDelete(string text, string? contextName = null)
        => ParseText(text, contextName).Delete
            ?? throw new FormatException("The OQuery text has no Delete clause.");

    public static InsertStatement ParseInsert(string text, string? contextName = null)
        => ParseText(text, contextName).Insert
            ?? throw new FormatException("The OQuery text has no Insert clause.");

    private static QueryStatement WithoutWrite((QueryStatement Statement, WriteClauses Writes) parsed)
    {
        if (parsed.Writes.Update is not null || parsed.Writes.Delete is not null || parsed.Writes.Insert is not null)
            throw new FormatException("The OQuery text has an Update, Delete or Insert clause. Use ParseText, ParseUpdate, ParseDelete or ParseInsert.");
        return parsed.Statement;
    }

    private static InsertStatement ToInsertStatement(QueryStatement selection, InsertClause insert)
        => new(selection.Entity)
        {
            Fields = insert.Fields,
            Values = insert.Rows
        };

    private static UpdateStatement ToUpdateStatement(QueryStatement selection, Dictionary<string, object?> update)
        => new(selection.Entity)
        {
            Filter = selection.Filter,
            Joins = selection.Joins,
            Contexts = selection.Contexts,
            Update = update
        };

    private static DeleteStatement ToDeleteStatement(QueryStatement selection, DeleteClause delete)
        => new(selection.Entity)
        {
            Projections = selection.Projections,
            Filter = selection.Filter,
            Sorts = selection.Sorts,
            Joins = selection.Joins,
            Skip = selection.Skip,
            Take = selection.Take,
            Contexts = selection.Contexts,
            Cascade = delete.Cascade,
            Confirm = delete.Confirm
        };

    private static (QueryStatement Statement, WriteClauses Writes) ParseWhole(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var groups = GroupStages(ReadBlocks(text));
        if (groups.Count == 0)
            throw new FormatException("An OQuery definition requires at least one query.");

        var queries = new Dictionary<string, QueryStatement>(StringComparer.OrdinalIgnoreCase);
        var writes = new Dictionary<string, WriteClauses>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in groups)
        {
            var name = group[0].Name;
            if (queries.ContainsKey(name))
                throw new FormatException($"The query context [{name}] is defined more than once.");
            queries.Add(name, BuildStatement(group, out var write));
            writes.Add(name, write);
        }
        var referencedContexts = queries
            .SelectMany(pair => (pair.Value.Joins ?? [])
                .Where(relation => !string.Equals(
                    pair.Key,
                    relation.RefContext,
                    StringComparison.OrdinalIgnoreCase)))
            .Select(relation => relation.RefContext)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rootName = groups.Select(group => group[0].Name)
            .FirstOrDefault(name => !referencedContexts.Contains(name))
            ?? throw new FormatException("need entiry point");
        var root = queries[rootName];
        var contexts = root.Contexts
            ?? throw new FormatException("The root OQuery definition cannot have null contexts.");

        foreach (var (name, statement) in queries)
            if (!string.Equals(name, rootName, StringComparison.OrdinalIgnoreCase))
                contexts.Add(name, statement);

        AddImplicitRecursiveContext(root, rootName);
        return (root, writes[rootName]);
    }

    private static (QueryStatement Statement, WriteClauses Writes) ParseContext(string text, string contextName)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(contextName);

        var groups = GroupStages(ReadBlocks(text, ignoreInvalidHeaders: true));
        var groupsByName = groups.ToDictionary(
            group => group[0].Name,
            StringComparer.OrdinalIgnoreCase);
        if (!groupsByName.TryGetValue(contextName, out var selectedGroup))
            throw new KeyNotFoundException($"The OQuery context [{contextName}] was not found.");

        var dependencies = new Dictionary<string, QueryStatementBase>(
            StringComparer.OrdinalIgnoreCase);
        var visiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AddDependencies(selectedGroup);
        var result = BuildStatement(selectedGroup, out var selectedWrites) with { Contexts = dependencies };
        AddImplicitRecursiveContext(result, selectedGroup[0].Name);
        return (result, selectedWrites);

        void AddDependencies(List<QueryBlock> group)
        {
            var header = group[0];
            foreach (var clause in group.SelectMany(block => block.Clauses).Where(clause => clause.Name == "join"))
            {
                var relation = ParseJoin(clause.Value);
                if (groupsByName.TryGetValue(relation.RefContext, out var relationGroup)
                    && IsNamedContext(relationGroup)
                    && !string.Equals(relationGroup[0].Name, header.Name, StringComparison.OrdinalIgnoreCase))
                    AddDependency(relationGroup);
            }

            // A source that shares the header's name is the physical entity, not a dependency on the header.
            if (groupsByName.TryGetValue(header.Entity, out var sourceGroup)
                && IsNamedContext(sourceGroup)
                && !string.Equals(sourceGroup[0].Name, header.Name, StringComparison.OrdinalIgnoreCase))
                AddDependency(sourceGroup);
        }

        void AddDependency(List<QueryBlock> group)
        {
            var name = group[0].Name;
            if (dependencies.ContainsKey(name))
                return;
            if (!visiting.Add(name))
                throw new FormatException("need entiry point");
            var definition = BuildStatement(group, out _);
            AddDependencies(group);
            dependencies.Add(name, definition);
            visiting.Remove(name);
        }

        static bool IsNamedContext(List<QueryBlock> group)
            => !string.Equals(group[0].Name, group[0].Entity, StringComparison.OrdinalIgnoreCase);
    }



    public static QueryStatement Parse(FileInfo file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return Parse(File.ReadAllText(file.FullName));
    }

    public static string Write(QueryStatement definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.ToText();
    }

    private static QueryStatement ParseBlock(QueryBlock block, out Dictionary<string, object?>? updates, out DeleteClause? delete, out InsertClause? insert)
    {
        updates = null;
        delete = null;
        insert = null;
        if (!block.HasSelect && !string.IsNullOrEmpty(block.Projection) && block.Clauses.Any(clause => clause.Name == "join"))
            throw new FormatException(
                $"[{block.Name}] has Join clauses and a header projection, so its projection must start with an explicit Select clause.");

        var whereFilters = new List<ConditionDefinition>();
        var sorts = new List<SortDefinition>();
        int? pageSize = null;
        int? skip = null;
        var relations = new List<JoinDefinition>();

        foreach (var clause in block.Clauses)
        {
            var value = clause.Value;
            switch (clause.Name)
            {
                case "where":
                    if (QueryDefinitionJsonParser.ParseFilter(value) is { } whereFilter)
                        whereFilters.Add(whereFilter);
                    break;
                case "orderby":
                    sorts = QueryDefinitionJsonParser.ParseSorts(value);
                    break;
                case "skip":
                    skip = ParseNonNegativeInt(value, "skip");
                    break;
                case "take":
                case "pagesize":
                case "limit":
                    pageSize = ParsePositiveInt(value, clause.Name);
                    break;
                case "join":
                    relations.Add(ParseJoin(value));
                    break;
                case "update":
                    if (updates is not null)
                        throw new FormatException($"[{block.Name}] has more than one Update clause.");
                    updates = ParseUpdateAssignments(value);
                    break;
                case "delete":
                    if (delete is not null)
                        throw new FormatException($"[{block.Name}] has more than one Delete clause.");
                    delete = ParseDeleteOptions(value, block.Name);
                    break;
                case "insert":
                    if (insert is not null)
                        throw new FormatException($"[{block.Name}] has more than one Insert clause.");
                    insert = ParseInsertClause(block, value);
                    break;
                default:
                    throw new FormatException($"Unknown OQuery clause [{clause.Name}].");
            }
        }

        if (updates is not null && delete is not null)
            throw new FormatException($"[{block.Name}] has both an Update and a Delete clause. Use one per query.");

        if (insert is not null)
        {
            if (updates is not null || delete is not null)
                throw new FormatException($"[{block.Name}] has an Insert clause with an Update or Delete clause. Use one write clause per query.");
            if (whereFilters.Count > 0 || relations.Count > 0 || sorts.Count > 0 || skip is not null || pageSize is not null)
                throw new FormatException($"[{block.Name}] has an Insert clause, which cannot be combined with Where, Join, OrderBy, Skip or Take.");
        }

        var projection = block.Projection.Trim();
        var isDistinct = System.Text.RegularExpressions.Regex.IsMatch(
            projection,
            @"^distinct\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (isDistinct)
            projection = projection["distinct".Length..].TrimStart();

        var definition = new QueryStatement(block.Entity)
        {
            // An Insert header is a field list, not a select projection, so it is read by ParseInsertClause.
            Projections = insert is null ? ParseProjection(projection) : [],
            Filter = CombineWhereFilters(whereFilters),
            Sorts = sorts,
            Take = pageSize,
            Skip = skip,
            Joins = relations,
            IsDistinct = isDistinct
        };
        return definition;
    }

    // The Delete clause takes optional words: Confirm (delete without a preview) and Cascade (also delete collection rows).
    private static DeleteClause ParseDeleteOptions(string value, string blockName)
    {
        var options = new HashSet<string>(StringComparer.Ordinal);
        foreach (var word in value.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var option = word.ToLowerInvariant();
            if (option is not ("confirm" or "cascade") || !options.Add(option))
                throw new FormatException($"[{blockName}] has an invalid Delete option [{word}]. Use Confirm and/or Cascade, once each.");
        }
        return new DeleteClause(
            options.Contains("confirm"),
            options.Contains("cascade"));
    }

    // One assignment per line: Field = <text>, Field = 123, Field = true, Field = null.
    private static Dictionary<string, object?> ParseUpdateAssignments(string value)
    {
        var assignments = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in value.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var match = System.Text.RegularExpressions.Regex.Match(
                line,
                @"^(?<field>[A-Za-z_][A-Za-z0-9_.]*)\s*=\s*(?<value>.+)$");
            if (!match.Success)
                throw new FormatException($"Invalid Update assignment [{line}]. Use Field = <value>.");

            var field = match.Groups["field"].Value;
            if (!assignments.TryAdd(field, ParseUpdateValue(match.Groups["value"].Value.Trim(), line)))
                throw new FormatException($"Update assigns [{field}] more than once.");
        }

        if (assignments.Count == 0)
            throw new FormatException("The Update clause needs at least one assignment.");
        return assignments;
    }

    private static object? ParseUpdateValue(string text, string line)
    {
        if (text.StartsWith('<') && text.EndsWith('>') && text.Length >= 2)
            return text[1..^1];
        if (string.Equals(text, "null", StringComparison.OrdinalIgnoreCase))
            return null;
        if (string.Equals(text, "true", StringComparison.OrdinalIgnoreCase))
            return true;
        if (string.Equals(text, "false", StringComparison.OrdinalIgnoreCase))
            return false;
        if (long.TryParse(text, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var integer))
            return integer;
        if (decimal.TryParse(text, System.Globalization.NumberStyles.AllowLeadingSign | System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var number))
            return number;

        throw new FormatException($"Invalid Update value in [{line}]. Wrap text values in angle brackets, e.g. <abc>.");
    }

    private static InsertClause ParseInsertClause(QueryBlock block, string value)
    {
        if (block.HasSelect)
            throw new FormatException($"[{block.Name}] has an Insert clause after Select. List the fields in the header instead.");

        var fields = block.Projection
            .Split([',', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        if (fields.Count == 0)
            throw new FormatException($"[{block.Name}] has an Insert clause but its header lists no fields.");
        foreach (var field in fields)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(field, @"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)?$"))
                throw new FormatException($"Invalid Insert field [{field}] in [{block.Name}]. Use Field or Relation.Field.");
        }

        var rows = new List<object[]>();
        foreach (var line in value.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var tokens = SplitInsertValues(line);
            if (tokens.Count != fields.Count)
                throw new FormatException(
                    $"Insert row [{line}] has {tokens.Count} values, but the header lists {fields.Count} fields.");
            rows.Add(tokens.Select(token => ParseInsertValue(token, line)).ToArray());
        }

        if (rows.Count == 0)
            throw new FormatException($"[{block.Name}] has an Insert clause without rows.");
        return new InsertClause(fields, rows);
    }

    // Splits one row at commas that are outside single quotes. A doubled quote inside a text value stays in the quotes.
    private static List<string> SplitInsertValues(string line)
    {
        var tokens = new List<string>();
        var quoted = false;
        var start = 0;
        for (var index = 0; index < line.Length; index++)
        {
            if (line[index] == '\'')
                quoted = !quoted;
            else if (line[index] == ',' && !quoted)
            {
                tokens.Add(line[start..index].Trim());
                start = index + 1;
            }
        }
        tokens.Add(line[start..].Trim());
        return tokens;
    }

    // Insert values: 'text' (a doubled quote writes one quote), numbers, true, false, and null.
    private static object ParseInsertValue(string text, string line)
    {
        if (text.Length >= 2 && text[0] == '\'' && text[^1] == '\'')
        {
            var inner = text[1..^1];
            if (inner.Replace("''", string.Empty).Contains('\''))
                throw new FormatException($"Invalid Insert value [{text}] in [{line}]. Double a quote inside text.");
            return inner.Replace("''", "'");
        }
        if (string.Equals(text, "null", StringComparison.OrdinalIgnoreCase))
            return null!;
        if (string.Equals(text, "true", StringComparison.OrdinalIgnoreCase))
            return true;
        if (string.Equals(text, "false", StringComparison.OrdinalIgnoreCase))
            return false;
        if (long.TryParse(text, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var integer))
            return integer;
        if (decimal.TryParse(text, System.Globalization.NumberStyles.AllowLeadingSign | System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var number))
            return number;

        throw new FormatException($"Invalid Insert value [{text}] in [{line}]. Wrap text values in single quotes, e.g. 'abc'.");
    }

    // Each Where clause is one AND-ed conjunct. A single Where keeps its own tree so existing text is unchanged.
    private static ConditionDefinition? CombineWhereFilters(IReadOnlyList<ConditionDefinition> filters)
        => filters.Count switch
        {
            0 => null,
            1 => filters[0],
            _ => new ConditionDefinition(LogicalOperator.And, filters.ToArray<IConditionDefintion>())
        };

    private static List<ProjectionDefinition> ParseProjection(string text)
    {
        foreach (var projection in FieldDefinitionParser.SplitTopLevel(text, ',', '\n'))
        {
            var clauseAfterAlias = System.Text.RegularExpressions.Regex.Match(
                projection.Trim(),
                "^(?<field>.+?)\\s*\\|\\s*(?<alias>[A-Za-z_][A-Za-z0-9_]*)\\s+" +
                "(?<clause>where|orderby|skip|take|join)\\s*$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!clauseAfterAlias.Success)
                continue;

            var field = clauseAfterAlias.Groups["field"].Value.Trim();
            var alias = clauseAfterAlias.Groups["alias"].Value;
            var clause = clauseAfterAlias.Groups["clause"].Value;
            throw new FormatException(
                $"Projection [{field} {alias} {clause}] has unexpected trailing text [{clause}]. " +
                $"Clauses such as {clause} must start on their own line.");
        }

        return QueryDefinitionJsonParser.ParseProjection(text);
    }

    private static JoinDefinition ParseJoin(string value)
    {
        var joinType = QueryJoinType.Inner;
        var join = value.Trim();
        foreach (var candidate in Enum.GetValues<QueryJoinType>())
        {
            var prefix = $"{candidate} join ";
            if (!join.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;
            joinType = candidate;
            join = join[prefix.Length..].Trim();
            break;
        }

        if (join.StartsWith("join ", StringComparison.OrdinalIgnoreCase))
            join = join[5..].Trim();

        var onIndex = join.IndexOf(" on ", StringComparison.OrdinalIgnoreCase);
        var target = onIndex < 0 ? join.Trim() : join[..onIndex].Trim();
        var condition = onIndex < 0 ? null : join[(onIndex + 4)..].Trim();
        var targetMatch = System.Text.RegularExpressions.Regex.Match(
            target,
            "^(?:\"(?<name>[^\"]+)\"|(?<name>[A-Za-z_][A-Za-z0-9_]*))" +
            "(?:\\s+(?:as\\s+)?(?<alias>[A-Za-z_][A-Za-z0-9_]*))?$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!targetMatch.Success)
            throw new FormatException($"Invalid join target [{target}].");
        var name = targetMatch.Groups["name"].Value;
        var alias = targetMatch.Groups["alias"].Success
            ? targetMatch.Groups["alias"].Value
            : null;
        if (string.Equals(alias, "as", StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException($"Invalid join target [{target}].");
        }
        if (string.IsNullOrWhiteSpace(name))
            throw new FormatException("A join requires a context name.");

        return new JoinDefinition(
            name,
            Alias: alias,
            Condition: condition is null ? null : QueryDefinitionJsonParser.ParseJoinCondition(condition),
            JoinType: joinType);
    }

    // A later stage may use only names the previous stage produces. A wildcard or an empty projection in the previous stage
    // produces unknown names, so the check is skipped for it.
    private static void ValidateStageNames(string consumerName, QueryStatement previous, QueryStatement next)
    {
        var projections = previous.Projections ?? [];
        if (projections.Count == 0 || projections.Any(projection => projection.ToText().EndsWith('*')))
            return;

        var produced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var projection in projections)
            if (projection.Alias is not null)
                produced.Add(projection.Alias);
            else if (projection.Field is FieldDefinition field)
                produced.Add(field.FieldName);

        foreach (var projection in next.Projections ?? [])
        {
            if (projection.Field is not FieldDefinition field)
                continue;
            if (!produced.Contains(field.FieldName) || field.FieldName.Contains('.'))
                throw new FormatException(
                    $"[{consumerName}] uses [{field.FieldName}], which the previous Select stage does not produce.");
        }
    }

    // Groups each header with the Select stages written after it. A stage block always follows its header directly.
    private static List<List<QueryBlock>> GroupStages(List<QueryBlock> blocks)
    {
        var groups = new List<List<QueryBlock>>();
        foreach (var source in blocks)
        foreach (var block in SplitWhereAfterLimit(source))
        {
            if (block.IsStage && groups.Count > 0)
                groups[^1].Add(block);
            else
                groups.Add([block]);
        }
        return groups;
    }

    // A Where after Skip or Take filters the rows those clauses kept, so it moves into an implicit stage that selects *.
    // Joins stay in the block they were written in, because joins belong to the first stage only.
    private static IEnumerable<QueryBlock> SplitWhereAfterLimit(QueryBlock block)
    {
        var limited = false;
        for (var index = 0; index < block.Clauses.Count; index++)
        {
            var clause = block.Clauses[index];
            if (clause.Name is "skip" or "take" or "pagesize" or "limit")
                limited = true;
            if (clause.Name != "where" || !limited)
                continue;

            var rest = block.Clauses.Skip(index).ToList();
            block.Clauses.RemoveRange(index, rest.Count);
            block.Clauses.AddRange(rest.Where(item => item.Name == "join"));
            var stage = new QueryBlock(block.Name, string.Empty, "*") { IsStage = true };
            stage.Clauses.AddRange(rest.Where(item => item.Name != "join"));

            yield return block;
            foreach (var next in SplitWhereAfterLimit(stage))
                yield return next;
            yield break;
        }

        yield return block;
    }


    // The first stage is the statement itself. Each later stage reads the stage before it and is stored in Stages.
    private static QueryStatement BuildStatement(List<QueryBlock> group, out WriteClauses writes)
    {
        var name = group[0].Name;
        var first = ParseBlock(group[0], out var update, out var delete, out var insert);
        var last = group.Count - 1;
        if (last > 0 && (update is not null || delete is not null || insert is not null))
            throw new FormatException($"[{name}] has Update, Delete or Insert in a Select stage that is not the last. Write clauses apply to the final stage only.");

        var stages = new List<QueryStageStatement>();
        var previous = first;
        for (var index = 1; index <= last; index++)
        {
            var block = group[index];
            if (block.Clauses.Any(clause => clause.Name == "join"))
                throw new FormatException($"[{name}] has Join clauses in a later Select stage. Joins are allowed only in the first stage.");

            var stage = ParseBlock(block, out var stageUpdate, out var stageDelete, out var stageInsert);
            if (index < last && (stageUpdate is not null || stageDelete is not null || stageInsert is not null))
                throw new FormatException($"[{name}] has Update, Delete or Insert in a Select stage that is not the last. Write clauses apply to the final stage only.");

            ValidateStageNames(name, previous, stage);
            stages.Add(new QueryStageStatement
            {
                Projections = stage.Projections,
                Filter = stage.Filter,
                Sorts = stage.Sorts,
                IsDistinct = stage.IsDistinct,
                Take = stage.Take,
                Skip = stage.Skip,
            });
            previous = stage;
            update = stageUpdate;
            delete = stageDelete;
            insert = stageInsert;
        }

        writes = new WriteClauses(update, delete, insert);
        return stages.Count == 0 ? first : first with { Stages = stages };
    }

    private static List<QueryBlock> ReadBlocks(string text, bool ignoreInvalidHeaders = false)
    {
        var blocks = new List<QueryBlock>();
        QueryBlock? current = null;
        foreach (var rawLine in text.Split(["\r\n", "\n"], StringSplitOptions.None).SelectMany(ExpandInlineClauses))
        {
            var line = NormalizeOrderBy(StripComment(rawLine).Trim());
            if (line.Length == 0 || line.StartsWith('#'))
                continue;

            // A header always contains ':'; an unindented line without one is a continuation (e.g. projection).
            if (rawLine.Length > 0 &&
                !char.IsWhiteSpace(rawLine[0]) &&
                !IsClauseLine(line) &&
                line.Contains(':'))
            {
                var separator = line.IndexOf(':');
                if (separator <= 0)
                {
                    if (ignoreInvalidHeaders)
                        continue;
                    throw new FormatException($"Invalid OQuery header [{line}].");
                }
                var header = line[..separator].Trim();
                var projection = line[(separator + 1)..].Trim();
                if (IsBareOrderKeyword(projection))
                {
                    if (ignoreInvalidHeaders)
                        continue;
                    throw new FormatException(BareOrderMessage(projection));
                }
                var headerMatch = System.Text.RegularExpressions.Regex.Match(
                    header,
                    "^(?:\"(?<nameQuoted>[^\"]+)\"|(?<name>[A-Za-z_][A-Za-z0-9_]*))" +
                    "(?:\\s+is\\s+(?:\"(?<entityQuoted>[^\"]+)\"|(?<entity>[A-Za-z_][A-Za-z0-9_]*)))?$",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (!headerMatch.Success)
                {
                    if (ignoreInvalidHeaders)
                        continue;
                    throw new FormatException($"Invalid OQuery header [{header}].");
                }
                var name = headerMatch.Groups["nameQuoted"].Success
                    ? headerMatch.Groups["nameQuoted"].Value
                    : headerMatch.Groups["name"].Value;
                var entity = headerMatch.Groups["entityQuoted"].Success
                    ? headerMatch.Groups["entityQuoted"].Value
                    : headerMatch.Groups["entity"].Success
                        ? headerMatch.Groups["entity"].Value
                    : name;
                current = new QueryBlock(name, entity, projection);
                blocks.Add(current);
                continue;
            }

            if (current is null)
            {
                if (ignoreInvalidHeaders)
                    continue;
                throw new FormatException($"A clause appears before a query header [{line}].");
            }
            if (IsBareOrderKeyword(line))
            {
                if (ignoreInvalidHeaders)
                    continue;
                throw new FormatException(BareOrderMessage(line));
            }
            if (!IsClauseLine(line))
            {
                AddContinuationLine(current, line);
                continue;
            }
            current.InProjection = false;
            if (current.JoinMultiLine)
                throw new FormatException(
                    $"A multi-line join must end with a comma before [{line}].");
            current.JoinOpen = false;
            current.JoinMultiLine = false;
            var typedJoin = System.Text.RegularExpressions.Regex.Match(
                line,
                "^(left|inner|right|full)\\s+join\\s+(.+)$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (typedJoin.Success)
            {
                AddClause(current, new(
                    "join",
                    $"{typedJoin.Groups[1].Value} join {typedJoin.Groups[2].Value}"));
                continue;
            }
            var clauseSeparator = line.IndexOf(' ');
            var keyword = clauseSeparator < 0 ? line : line[..clauseSeparator];
            var value = clauseSeparator < 0 ? string.Empty : line[(clauseSeparator + 1)..].Trim();
            if (string.Equals(keyword, "select", StringComparison.OrdinalIgnoreCase))
            {
                if (current.HasSelect || !string.IsNullOrEmpty(current.Projection))
                {
                    current = new QueryBlock(current.Name, string.Empty, string.Empty) { IsStage = true };
                    blocks.Add(current);
                }
                current.HasSelect = true;
                current.Projection = value;
                current.InProjection = true;
                continue;
            }
            if (clauseSeparator <= 0 && !IsBareWriteClause(keyword))
                throw new FormatException($"Invalid OQuery clause [{line}].");
            AddClause(current, new(keyword.ToLowerInvariant(), value));
        }

        return blocks;
    }

    // A header may start its first clause on the same line, e.g. "Departments: Where Id = 1 Delete Cascade".
    // Such a line is expanded into the bare header followed by one indented clause line per clause.
    private static IEnumerable<string> ExpandInlineClauses(string rawLine)
    {
        var line = StripComment(rawLine).Trim();
        if (rawLine.Length == 0 || char.IsWhiteSpace(rawLine[0]) || IsClauseLine(line) || !line.Contains(':'))
            return [rawLine];

        var separator = line.IndexOf(':');
        var remainder = line[(separator + 1)..].Trim();
        if (!InlineClauseStart.IsMatch(remainder))
            return [rawLine];

        var expanded = new List<string> { line[..(separator + 1)] };
        expanded.AddRange(SplitInlineClauses(remainder).Select(clause => $"  {clause}"));
        return expanded;
    }

    // Splits at clause keywords that start a word outside quotes and parentheses.
    private static List<string> SplitInlineClauses(string text)
    {
        var clauses = new List<string>();
        var start = 0;
        var depth = 0;
        var quote = '\0';
        for (var index = 1; index < text.Length; index++)
        {
            var character = text[index];
            if (quote != '\0')
            {
                if (character == quote)
                    quote = '\0';
                continue;
            }
            if (character is '\'' or '"')
                quote = character;
            else if (character == '(')
                depth++;
            else if (character == ')')
                depth--;
            else if (depth == 0 && !char.IsWhiteSpace(character) && char.IsWhiteSpace(text[index - 1]) &&
                     InlineClauseStart.Match(text, index).Success)
            {
                clauses.Add(text[start..index].Trim());
                start = index;
            }
        }
        clauses.Add(text[start..].Trim());
        return clauses;
    }

    private static readonly System.Text.RegularExpressions.Regex InlineClauseStart = new(
        @"\G(?:where|skip|take|orderby|order\s+by|(?:left|inner|right|full)\s+join|join|delete|update|insert)(?=\s|$)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    // A join is one line by default. A join that continues onto another line (an On line or an
    // open condition) must end with a top-level comma before the projection.
    private static void AddClause(QueryBlock block, QueryClause clause)
    {
        block.Clauses.Add(clause);
        if (clause.Name == "join")
            UpdateJoinState(block, clause);
    }

    private static void AddContinuationLine(QueryBlock block, string line)
    {
        var last = block.Clauses.Count > 0 ? block.Clauses[^1] : null;
        if (block.InProjection)
        {
            block.Projection = $"{block.Projection}\n{line}".Trim();
            return;
        }
        if (last is { Name: "join" } && (block.JoinOpen || IsJoinConditionLine(line)))
        {
            last.Value = $"{last.Value} {line}".Trim();
            block.JoinMultiLine = true;
            UpdateJoinState(block, last);
            return;
        }
        if (last is null || last.Name == "join")
        {
            if (block.JoinMultiLine)
                throw new FormatException(
                    $"Unexpected line [{line}] after a join. A multi-line join must end with a comma " +
                    "before the Select clause.");
            if (last is { Name: "join" })
                throw new FormatException(
                    $"Unexpected line [{line}] after a join. Start the projection with Select, " +
                    "or keep its condition on the join line or on a line starting with On.");
            block.InProjection = true;
            block.Projection = line;
            return;
        }
        if (last.Name is "update" or "insert")
        {
            last.Value = $"{last.Value}\n{line}";
            return;
        }
        last.Value = $"{last.Value} {line}".Trim();
    }

    private static void UpdateJoinState(QueryBlock block, QueryClause join)
    {
        if (TryEndJoinWithComma(join))
        {
            block.JoinOpen = false;
            block.JoinMultiLine = false;
            return;
        }
        block.JoinOpen = !IsCompleteJoin(join.Value);
    }

    private static bool IsJoinConditionLine(string line)
        => System.Text.RegularExpressions.Regex.IsMatch(
            line,
            "^on\\s",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static bool IsCompleteJoin(string value)
    {
        if (System.Text.RegularExpressions.Regex.IsMatch(
            value,
            "(?:\\b(?:and|or|not|is|in|like|between|on)|[=+\\-*/(,<!])\\s*$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            return false;
        try
        {
            ParseJoin(value);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static bool TryEndJoinWithComma(QueryClause join)
    {
        var trimmed = join.Value.TrimEnd();
        if (!trimmed.EndsWith(',') || !IsTopLevelFinalComma(trimmed))
            return false;
        join.Value = trimmed[..^1].TrimEnd();
        return true;
    }

    private static bool IsTopLevelFinalComma(string text)
    {
        var depth = 0;
        var quote = '\0';
        for (var index = 0; index < text.Length - 1; index++)
        {
            var character = text[index];
            if (quote != '\0')
            {
                if (character == quote)
                    quote = '\0';
            }
            else if (character is '\'' or '"')
                quote = character;
            else if (character is '(' or '[')
                depth++;
            else if (character is ')' or ']')
                depth--;
        }
        return depth == 0 && quote == '\0';
    }

    private static string StripComment(string line)
    {
        var quote = '\0';
        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];
            if (quote != '\0')
            {
                if (character == quote && (index == 0 || line[index - 1] != '\\'))
                    quote = '\0';
                continue;
            }
            if (character is '\'' or '"')
                quote = character;
            else if (character == '#')
                return line[..index];
        }
        return line;
    }

    private static int ParsePositiveInt(string value, string name)
        => int.TryParse(UnwrapNumericValue(value), out var result) && result > 0
            ? result
            : throw new FormatException($"{name} must be a positive integer.");

    private static int ParseNonNegativeInt(string value, string name)
        => int.TryParse(UnwrapNumericValue(value), out var result) && result >= 0
            ? result
            : throw new FormatException($"{name} must be a non-negative integer.");

    private static string UnwrapNumericValue(string value)
    {
        var trimmed = value.Trim();
        return trimmed.Length >= 2 &&
            trimmed[0] == '<' &&
            trimmed[^1] == '>'
            ? trimmed[1..^1].Trim()
            : trimmed;
    }

    private static void AddImplicitRecursiveContext(QueryStatement root, string rootName)
    {
        if (string.Equals(rootName, root.Entity, StringComparison.OrdinalIgnoreCase))
            return;

        var relation = root.Joins?.FirstOrDefault(candidate =>
            string.Equals(candidate.RefContext, rootName, StringComparison.OrdinalIgnoreCase));
        if (relation is null || root.Contexts is null || root.Contexts.ContainsKey(rootName))
            return;

        var alias = string.IsNullOrWhiteSpace(relation.Alias) ? rootName : relation.Alias;
        var contextFieldAliases = (root.Projections ?? [])
            .Select(projection => (Field: projection.Field, projection.Alias))
            .Where(item => item.Field is FieldDefinition field
                && !field.FieldName.Contains('.')
                && !string.IsNullOrWhiteSpace(item.Alias))
            .ToDictionary(
                item => ((FieldDefinition)item.Field).FieldName,
                item => item.Alias!,
                StringComparer.OrdinalIgnoreCase);
        var projectionText = (root.Projections ?? [])
            .Select(projection => projection.ToText())
            .Select(text => System.Text.RegularExpressions.Regex.Replace(
                text,
                $@"(?<![A-Za-z0-9_]){System.Text.RegularExpressions.Regex.Escape(alias)}\.",
                $"{rootName}.",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            .Select(text => System.Text.RegularExpressions.Regex.Replace(
                text,
                $@"(?<context>{System.Text.RegularExpressions.Regex.Escape(rootName)})\.(?<field>[A-Za-z_][A-Za-z0-9_]*)",
                match => $"{match.Groups["context"].Value}.{contextFieldAliases.GetValueOrDefault(match.Groups["field"].Value, match.Groups["field"].Value)}",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase));
        root.Contexts[rootName] = new QueryStatement(root.Entity)
        {
            Projections = projectionText.SelectMany(ProjectionDefinitionParser.Parse).ToList(),
        };
    }

    private static bool IsBareWriteClause(string keyword)
        => string.Equals(keyword, "update", StringComparison.OrdinalIgnoreCase)
            || string.Equals(keyword, "delete", StringComparison.OrdinalIgnoreCase)
            || string.Equals(keyword, "insert", StringComparison.OrdinalIgnoreCase);

    // "Order By" is the same clause as "OrderBy"; it is rewritten at the start of a line so the keyword lookup sees one word.
    private static string NormalizeOrderBy(string line)
        => System.Text.RegularExpressions.Regex.Replace(
            line,
            @"^order\s+by(?=\s|$)",
            "OrderBy",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    // A bare "Order" is not a clause keyword; only "OrderBy" and "Order By" are. A field literally named Order alone is still a projection.
    private static readonly System.Text.RegularExpressions.Regex BareOrderKeyword = new(
        @"^order(?=\s+(?!by(?:\s|$))\S)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static bool IsBareOrderKeyword(string text) => BareOrderKeyword.IsMatch(text);

    private static string BareOrderMessage(string text)
        => $"Invalid OQuery clause [{text}]. Use OrderBy or Order By; Order alone is not a clause keyword.";

    private static bool IsClauseLine(string line)
        => System.Text.RegularExpressions.Regex.IsMatch(
            line,
            "^(where|select|orderby|skip|take|join|update|delete|insert)(?:\\s|$)|" +
            "^(left|inner|right|full)\\s+join\\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private sealed class QueryBlock(string name, string entity, string projection)
    {
        public string Name { get; set; } = name;
        public string Entity { get; set; } = entity;
        public string Projection { get; set; } = projection;
        public bool InProjection { get; set; } = projection.Length > 0;
        public bool HasSelect { get; set; }
        public bool JoinOpen { get; set; }
        public bool JoinMultiLine { get; set; }
        // A later Select stage of the header above it; it reads the previous stage.
        public bool IsStage { get; init; }
        public List<QueryClause> Clauses { get; } = [];
    }

    private sealed class QueryClause(string name, string value)
    {
        public string Name { get; } = name;
        public string Value { get; set; } = value;
    }
}
