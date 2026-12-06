using OQuery.QueryBuilderDto.Parsers;

namespace OQuery.QueryDefinitions.Parsers;

public static class QueryDefinitionOQueryParser
{
    /// <summary>A parsed OQuery text: a query, an Update statement, or a Delete statement, depending on the selected block's clause.</summary>
    public sealed record OQueryText(QueryStatement? Query, UpdateStatement? Update, DeleteStatement? Delete = null);

    // The clauses of one block that change rows. A block has at most one of them.
    private sealed record WriteClauses(Dictionary<string, object?>? Update, DeleteClause? Delete);

    private sealed record DeleteClause(bool Confirm, bool Cascade);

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

    private static QueryStatement WithoutWrite((QueryStatement Statement, WriteClauses Writes) parsed)
    {
        if (parsed.Writes.Update is not null || parsed.Writes.Delete is not null)
            throw new FormatException("The OQuery text has an Update or Delete clause. Use ParseText, ParseUpdate or ParseDelete.");
        return parsed.Statement;
    }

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

        var blocks = ReadBlocks(text);
        if (blocks.Count == 0)
            throw new FormatException("An OQuery definition requires at least one query.");

        var queries = new Dictionary<string, QueryStatement>(StringComparer.OrdinalIgnoreCase);
        var writes = new Dictionary<string, WriteClauses>(StringComparer.OrdinalIgnoreCase);
        foreach (var block in blocks)
        {
            queries.Add(block.Name, ParseBlock(block, out var update, out var delete));
            writes.Add(block.Name, new WriteClauses(update, delete));
        }
        var referencedContexts = queries
            .SelectMany(pair => (pair.Value.Joins ?? [])
                .Where(relation => !string.Equals(
                    pair.Key,
                    relation.RefContext,
                    StringComparison.OrdinalIgnoreCase)))
            .Select(relation => relation.RefContext)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rootBlock = blocks.FirstOrDefault(block => !referencedContexts.Contains(block.Name))
            ?? throw new FormatException("need entiry point");
        var root = queries[rootBlock.Name];
        var contexts = root.Contexts
            ?? throw new FormatException("The root OQuery definition cannot have null contexts.");

        foreach (var block in blocks)
        {
            if (ReferenceEquals(block, rootBlock))
                continue;
            if (!contexts.TryAdd(block.Name, queries[block.Name]))
                throw new FormatException($"The query context [{block.Name}] is defined more than once.");
        }

        AddImplicitRecursiveContext(root, rootBlock.Name);
        return (root, writes[rootBlock.Name]);
    }

    private static (QueryStatement Statement, WriteClauses Writes) ParseContext(string text, string contextName)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(contextName);

        var blocks = ReadBlocks(text, ignoreInvalidHeaders: true);
        var blocksByName = blocks.ToDictionary(
            block => block.Name,
            StringComparer.OrdinalIgnoreCase);
        if (!blocksByName.TryGetValue(contextName, out var selectedBlock))
            throw new KeyNotFoundException($"The OQuery context [{contextName}] was not found.");

        var dependencies = new Dictionary<string, QueryStatementBase>(
            StringComparer.OrdinalIgnoreCase);
        var visiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AddDependencies(selectedBlock);
        var selected = ParseBlock(selectedBlock, out var selectedUpdate, out var selectedDelete);
        var result = new QueryStatement(selected.Entity)
        {
            Projections = selected.Projections,
            Filter = selected.Filter,
            Sorts = selected.Sorts,
            IsDistinct = selected.IsDistinct,
            Take = selected.Take,
            Skip = selected.Skip,
            Joins = selected.Joins,
            Contexts = dependencies
        };
        AddImplicitRecursiveContext(result, selectedBlock.Name);
        return (result, new WriteClauses(selectedUpdate, selectedDelete));

        void AddDependencies(QueryBlock block)
        {
            if (block.Clauses.Any(clause => clause.Name == "join"))
            {
                foreach (var clause in block.Clauses.Where(clause => clause.Name == "join"))
                {
                    var relation = ParseJoin(clause.Value);
                    if (blocksByName.TryGetValue(relation.RefContext, out var relationBlock)
                        && IsNamedContext(relationBlock)
                        && !string.Equals(
                            relationBlock.Name,
                            block.Name,
                            StringComparison.OrdinalIgnoreCase))
                        AddDependency(relationBlock);
                }
            }

            if (blocksByName.TryGetValue(block.Entity, out var sourceBlock)
                && IsNamedContext(sourceBlock))
                AddDependency(sourceBlock);
        }

        void AddDependency(QueryBlock block)
        {
            if (dependencies.ContainsKey(block.Name))
                return;
            if (!visiting.Add(block.Name))
                throw new FormatException("need entiry point");
            var definition = ParseBlock(block, out _, out _);
            AddDependencies(block);
            dependencies.Add(block.Name, definition);
            visiting.Remove(block.Name);
        }

        static bool IsNamedContext(QueryBlock block)
            => !string.Equals(block.Name, block.Entity, StringComparison.OrdinalIgnoreCase);
    }



    public static QueryStatement Parse(FileInfo file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return Parse(File.ReadAllText(file.FullName));
    }

    public static string Write(QueryStatement definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var lines = new List<string>();
        var rootName = definition.Contexts?.ContainsKey(definition.Entity) == true
            ? GetUniqueRootName(definition.Contexts)
            : definition.Entity;
        WriteBlock(lines, rootName, definition.Entity, definition, string.Empty);
        foreach (var (name, context) in definition.Contexts ?? [])
            WriteBlock(lines, name, GetSourceEntity(context, name), context, string.Empty);
        return string.Join(Environment.NewLine, lines);
    }

    private static QueryStatement ParseBlock(QueryBlock block, out Dictionary<string, object?>? updates, out DeleteClause? delete)
    {
        updates = null;
        delete = null;
        if (!block.HasSelect && block.Clauses.Any(clause => clause.Name == "join"))
            throw new FormatException(
                $"[{block.Name}] has Join clauses, so its projection must start with an explicit Select clause.");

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
                case "sort":
                case "order":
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
                default:
                    throw new FormatException($"Unknown OQuery clause [{clause.Name}].");
            }
        }

        if (updates is not null && delete is not null)
            throw new FormatException($"[{block.Name}] has both an Update and a Delete clause. Use one per query.");

        var projection = block.Projection.Trim();
        var isDistinct = System.Text.RegularExpressions.Regex.IsMatch(
            projection,
            @"^distinct\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (isDistinct)
            projection = projection["distinct".Length..].TrimStart();

        var definition = new QueryStatement(block.Entity)
        {
            Projections = ParseProjection(projection),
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
                "(?<clause>where|order|orderby|skip|take|join)\\s*$",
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

    private static List<QueryBlock> ReadBlocks(string text, bool ignoreInvalidHeaders = false)
    {
        var blocks = new List<QueryBlock>();
        QueryBlock? current = null;
        foreach (var rawLine in text.Split(["\r\n", "\n"], StringSplitOptions.None).SelectMany(ExpandInlineClauses))
        {
            var line = StripComment(rawLine).Trim();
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
                    throw new FormatException(
                        $"[{current.Name}] has more than one projection. Use a single Select clause.");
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
        @"\G(?:where|skip|take|orderby|order|(?:left|inner|right|full)\s+join|join|delete|update)(?=\s|$)",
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
        if (last.Name == "update")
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

    // Packs projections into lines no wider than ProjectionLineWidth. An item with StartsLine begins a new line, and a line that breaks keeps its trailing ", ".
    // The first line starts with firstLinePrefix and later lines with continuationIndent. A projection wider than the limit still gets a line of its own.
    private const int ProjectionLineWidth = 120;

    private sealed record ProjectionItem(string Text, bool StartsLine);

    // A custom field (computed, constant, or aliased) gets a line of its own, and so does the first field of another relation.
    private static List<ProjectionItem> LayoutProjections(IReadOnlyList<ProjectionDefinition> projections)
    {
        var items = new List<ProjectionItem>(projections.Count);
        string? previousRelation = null;
        for (var index = 0; index < projections.Count; index++)
        {
            var relation = RelationOf(projections[index]);
            var startsLine = index > 0 && (relation is null || previousRelation is null || relation != previousRelation);
            items.Add(new ProjectionItem(projections[index].ToText(), startsLine));
            previousRelation = relation;
        }
        return items;
    }

    // The relation a plain field belongs to: "Items" for Items.Quantity and "" for a root field. Custom fields have none.
    private static string? RelationOf(ProjectionDefinition projection)
    {
        if (projection.Alias is not null || projection.Field is not FieldDefinition field)
            return null;
        var dot = field.FieldName.LastIndexOf('.');
        return dot < 0 ? string.Empty : field.FieldName[..dot];
    }

    private static List<string> WrapProjections(string firstLinePrefix, IReadOnlyList<ProjectionItem> items, string continuationIndent)
    {
        var lines = new List<string>();
        var current = firstLinePrefix;
        var lineHasProjection = false;
        for (var index = 0; index < items.Count; index++)
        {
            var item = index == items.Count - 1 ? items[index].Text : items[index].Text + ",";
            if (!lineHasProjection)
                current += item;
            else if (!items[index].StartsLine && current.Length + 2 + item.Length <= ProjectionLineWidth)
                current += " " + item;
            else
            {
                lines.Add(current + " ");
                current = continuationIndent + item;
            }
            lineHasProjection = true;
        }
        lines.Add(current);
        return lines;
    }

    private static void WriteBlock(
        List<string> lines,
        string name,
        string entity,
        QueryStatementBase definition,
        string indent)
    {
        var header = string.Equals(name, entity, StringComparison.OrdinalIgnoreCase)
            ? FormatIdentifier(name)
            : $"{FormatIdentifier(name)} is {FormatIdentifier(entity)}";
        var projections = LayoutProjections(definition.Projections ?? []);
        var projectionPrefix = definition.IsDistinct ? "distinct " : string.Empty;
        var continuationIndent = $"{indent}    ";
        var joins = definition.Joins ?? [];
        if (joins.Count > 0)
        {
            lines.Add($"{indent}{header}:");
            foreach (var relation in joins)
                lines.Add($"{indent}  {FormatJoin(relation)}");
            if (projections.Count > 0)
                lines.AddRange(WrapProjections($"{indent}  Select {projectionPrefix}", projections, continuationIndent));
        }
        else
        {
            lines.AddRange(WrapProjections($"{indent}{header}: {projectionPrefix}", projections, continuationIndent));
        }
        if (definition.Filter is not null)
            lines.Add($"{indent}  Where {definition.Filter.ToText().Replace(" <NULL>", string.Empty, StringComparison.Ordinal)}");
        if (definition.Sorts is { Count: > 0 })
            lines.Add($"{indent}  Order {string.Join(", ", definition.Sorts.Select(FormatSort))}");
        var skip = definition.Skip;
        if (skip is not null && skip > 0)
            lines.Add($"{indent}  Skip {skip}");
        if (definition.Take is not null)
            lines.Add($"{indent}  Take {definition.Take}");
    }

    private static string FormatJoin(JoinDefinition relation)
    {
        var joinType = relation.JoinType?.ToString() ?? nameof(QueryJoinType.Left);
        var join = $"{joinType} Join {FormatIdentifier(relation.RefContext)}";
        if (!string.IsNullOrWhiteSpace(relation.Alias))
            join += $" {relation.Alias}";
        if (relation.Condition is not null)
            join += $" On {relation.Condition.ToText()}";
        return join;
    }

    private static string GetSourceEntity(QueryStatementBase definition, string name)
        => definition.Entity;

    private static bool IsBareWriteClause(string keyword)
        => string.Equals(keyword, "update", StringComparison.OrdinalIgnoreCase)
            || string.Equals(keyword, "delete", StringComparison.OrdinalIgnoreCase);

    private static bool IsClauseLine(string line)
        => System.Text.RegularExpressions.Regex.IsMatch(
            line,
            "^(where|select|order|orderby|skip|take|join|update|delete)(?:\\s|$)|" +
            "^(left|inner|right|full)\\s+join\\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static string FormatIdentifier(string value)
        => System.Text.RegularExpressions.Regex.IsMatch(
            value,
            "^[A-Za-z_][A-Za-z0-9_]*$",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant)
            ? value
            : $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private static string GetUniqueRootName(
        IReadOnlyDictionary<string, QueryStatementBase> contexts)
    {
        const string baseName = "Query";
        var name = baseName;
        var suffix = 1;
        while (contexts.ContainsKey(name))
            name = $"{baseName}{suffix++}";
        return name;
    }

    private static string FormatSort(SortDefinition sort)
        => $"{sort.Field.ToText()} {(sort.Direction == QuerySortDirection.Descending ? "DESC" : "ASC")}";

    private sealed class QueryBlock(string name, string entity, string projection)
    {
        public string Name { get; } = name;
        public string Entity { get; } = entity;
        public string Projection { get; set; } = projection;
        public bool InProjection { get; set; } = projection.Length > 0;
        public bool HasSelect { get; set; }
        public bool JoinOpen { get; set; }
        public bool JoinMultiLine { get; set; }
        public List<QueryClause> Clauses { get; } = [];
    }

    private sealed class QueryClause(string name, string value)
    {
        public string Name { get; } = name;
        public string Value { get; set; } = value;
    }
}
