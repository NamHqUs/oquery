using System.Text.RegularExpressions;

namespace OQuery;

// Writes a statement as OQuery text. Projections wrap within ProjectionLineWidth and a new relation starts a line.
internal static class QueryStatementWriter
{
    private const int ProjectionLineWidth = 120;

    public static string Write(QueryStatement definition)
    {
        var lines = new List<string>();
        var rootName = definition.Contexts?.ContainsKey(definition.Entity) == true
            ? UniqueRootName(definition.Contexts)
            : definition.Entity;
        WriteBlock(lines, rootName, definition.Entity, definition, string.Empty);
        foreach (var (name, context) in definition.Contexts ?? [])
            WriteBlock(lines, name, context.Entity, context, string.Empty);
        return string.Join(Environment.NewLine, lines);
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
        var continuationIndent = $"{indent}    ";
        var joins = definition.Joins ?? [];
        // A first stage that selects everything is written as "*" when later stages follow, so the first Select is not read as the header projection.
        var firstProjections = definition.Projections is { Count: > 0 } || definition.Stages is not { Count: > 0 }
            ? definition.Projections ?? []
            : [new ProjectionDefinition(new FieldDefinition("*"))];
        var projections = LayoutProjections(firstProjections);
        var projectionPrefix = definition.IsDistinct ? "distinct " : string.Empty;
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
        WriteClauses(lines, definition, indent);

        foreach (var stage in definition.Stages ?? [])
        {
            var stagePrefix = stage.IsDistinct ? "distinct " : string.Empty;
            lines.AddRange(WrapProjections(
                $"{indent}  Select {stagePrefix}",
                LayoutProjections(stage.Projections ?? []),
                continuationIndent));
            WriteClauses(lines, stage, indent);
        }
    }

    private static void WriteClauses(List<string> lines, QueryStageStatement stage, string indent)
    {
        if (stage.Filter is not null)
            lines.Add($"{indent}  Where {stage.Filter.ToText().Replace(" <NULL>", string.Empty, StringComparison.Ordinal)}");
        if (stage.Sorts is { Count: > 0 })
            lines.Add($"{indent}  OrderBy {string.Join(", ", stage.Sorts.Select(FormatSort))}");
        if (stage.Skip is { } skip && skip > 0)
            lines.Add($"{indent}  Skip {skip}");
        if (stage.Take is not null)
            lines.Add($"{indent}  Take {stage.Take}");
    }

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

    // Packs projections into lines no wider than ProjectionLineWidth. An item with StartsLine begins a new line, and a line that breaks keeps its trailing ", ".
    // The first line starts with firstLinePrefix and later lines with continuationIndent. A projection wider than the limit still gets a line of its own.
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

    private static string FormatIdentifier(string value)
        => Regex.IsMatch(value, "^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant)
            ? value
            : $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private static string UniqueRootName(IReadOnlyDictionary<string, QueryStatementBase> contexts)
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
}
