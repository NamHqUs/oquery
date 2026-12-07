#pragma warning disable IDE0130
using System.Collections.ObjectModel;

namespace OQuery;
#pragma warning restore IDE0130

// One Select stage. The first stage is the statement itself (QueryStatementBase); later stages read the stage before them.
public record QueryStageStatement
{
    public List<ProjectionDefinition>? Projections { get; init; } = null;
    public ConditionDefinition? Filter { get; init; } = null;
    public List<SortDefinition>? Sorts { get; init; } = null;
    public bool IsDistinct { get; init; }
    public int? Take { get; init; } = null;
    public int? Skip { get; init; } = null;

    public QueryStageStatement() { }
}

public record QueryStatementBase : QueryStageStatement
{
    public string Entity { get; }
    public List<JoinDefinition>? Joins { get; init; } = null;
    // Stages after the first, in order. Each reads the stage before it.
    public List<QueryStageStatement>? Stages { get; init; } = null;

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

    // The statement as OQuery text. Parsing the text gives back the same statement.
    public string ToText() => QueryStatementWriter.Write(this);

    // Paging applies to the final Select stage, which produces the rows.
    public QueryStatement WithFinalPaging(int? skip, int? take)
    {
        if (Stages is not { Count: > 0 } stages)
            return this with { Skip = skip, Take = take };

        return this with { Stages = [.. stages[..^1], stages[^1] with { Skip = skip, Take = take }] };
    }
}
