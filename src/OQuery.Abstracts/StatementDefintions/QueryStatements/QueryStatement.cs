#pragma warning disable IDE0130
using System.Text;

namespace OQuery;
#pragma warning restore IDE0130

public record QueryStatementBase
{
    public string Entity { get;  }
    public List<ProjectionDefinition>? Projections { get; init; } = null;
    public ConditionDefinition? Filter { get;  init; } = null;
    public List<SortDefinition>? Sorts { get; init; } = null;
    public bool IsDistinct { get; init; }
    public int? Take { get; init; } = null;
    public int? Skip { get;  init; } = null;
    public List<JoinDefinition>? Joins { get;  init; } = null;

    public QueryStatementBase(string entity)
    {
        Entity = entity;
    }
}

public record QueryStatement : QueryStatementBase
{
    public QueryStatement(string entity) : base(entity) { }

    public Dictionary<string, QueryStatementBase>? Contexts { get; init; } =
        new(StringComparer.OrdinalIgnoreCase);

    public string ToText()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Entity: {Entity} ")
        .AppendLine($"Projections: {string.Join(", ", Projections?.Select(p => p.ToText()) ?? [])}")
        .AppendLine($"Filter: {Filter?.ToText() ?? "null"}")
        .AppendLine($"Sorts: {string.Join(", ", Sorts?.Select(s => s.ToText()) ?? [])}")
        .AppendLine($"Take: {Take?.ToString() ?? "null"}")
        .AppendLine($"Skip: {Skip?.ToString() ?? "null"}");

        foreach(var join in Joins ?? [])
            sb.AppendLine($"Join: {join.JoinType} {join.RefContext} {join.Alias} ON {join.Condition?.ToText() ?? "null"}");

        return sb.ToString();
    }
}
