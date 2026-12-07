using System.Text.RegularExpressions;

namespace OQuery;

// Lowers Select stages into the statement form the compiler reads. A stage joins the SELECT before it when that keeps the same
// rows; any other stage becomes a named context that the stage reads.
internal static class QueryStageLowering
{
    private static readonly Regex PlainProjection = new(
        @"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*(\s+(as\s+)?[A-Za-z_][A-Za-z0-9_]*)?$",
        RegexOptions.IgnoreCase);

    public static QueryStatement Lower(QueryStatement query)
    {
        if (query.Stages is not { Count: > 0 } stages)
            return query;

        var contexts = new Dictionary<string, QueryStatementBase>(StringComparer.OrdinalIgnoreCase);
        if (query.Contexts is not null)
            foreach (var (name, context) in query.Contexts)
                contexts.Add(name, context);

        var current = new QueryStatementBase(query.Entity)
        {
            Projections = query.Projections,
            Filter = query.Filter,
            Sorts = query.Sorts,
            IsDistinct = query.IsDistinct,
            Take = query.Take,
            Skip = query.Skip,
            Joins = query.Joins,
        };
        for (var index = 0; index < stages.Count; index++)
        {
            var stage = stages[index];
            if (CanMerge(current, stage))
            {
                current = Merge(current, stage);
                continue;
            }

            var name = UniqueContextName(contexts, query.Entity, index + 1);
            contexts.Add(name, current);
            current = new QueryStatementBase(name)
            {
                Projections = stage.Projections,
                Filter = stage.Filter,
                Sorts = stage.Sorts,
                IsDistinct = stage.IsDistinct,
                Take = stage.Take,
                Skip = stage.Skip,
            };
        }

        return new QueryStatement(current.Entity)
        {
            Projections = current.Projections,
            Filter = current.Filter,
            Sorts = current.Sorts,
            IsDistinct = current.IsDistinct,
            Take = current.Take,
            Skip = current.Skip,
            Joins = current.Joins,
            Contexts = contexts,
        };
    }

    private static string UniqueContextName(Dictionary<string, QueryStatementBase> contexts, string entity, int stageNumber)
    {
        var name = $"{entity}_Stage{stageNumber}";
        while (contexts.ContainsKey(name))
            name += "_";
        return name;
    }

    // The earlier SELECT must keep every row, and both sides must be plain field lists so names can be substituted.
    private static bool CanMerge(QueryStatementBase previous, QueryStageStatement stage)
        => previous.Take is null
            && previous.Skip is null
            && !previous.IsDistinct
            && (previous.Sorts is null || previous.Sorts.Count == 0)
            && AreAllPlain(previous.Projections)
            && AreAllPlain(stage.Projections)
            && stage.Projections!.All(projection => Produces(previous.Projections!, projection));

    private static bool AreAllPlain(List<ProjectionDefinition>? projections)
        => projections is { Count: > 0 } && projections.All(projection => PlainProjection.IsMatch(projection.ToText()));

    private static bool Produces(List<ProjectionDefinition> projections, ProjectionDefinition projection)
        => projection.Field is FieldDefinition field
            && projections.Any(previous => string.Equals(OutputName(previous), field.FieldName, StringComparison.OrdinalIgnoreCase));

    private static string? OutputName(ProjectionDefinition projection)
        => projection.Alias ?? (projection.Field as FieldDefinition)?.FieldName;

    private static QueryStatementBase Merge(QueryStatementBase previous, QueryStageStatement stage)
        => new(previous.Entity)
        {
            Projections = ComposeProjections(previous.Projections!, stage.Projections!),
            Filter = CombineFilters(previous.Filter, stage.Filter),
            Sorts = stage.Sorts,
            IsDistinct = stage.IsDistinct,
            Take = stage.Take,
            Skip = stage.Skip,
            Joins = previous.Joins,
        };

    // The later stage names the earlier outputs, so each name becomes the earlier definition, renamed by any later alias.
    private static List<ProjectionDefinition> ComposeProjections(
        List<ProjectionDefinition> previous,
        List<ProjectionDefinition> next)
    {
        var composed = new List<ProjectionDefinition>(next.Count);
        foreach (var projection in next)
        {
            var source = previous.First(candidate =>
                string.Equals(OutputName(candidate), ((FieldDefinition)projection.Field).FieldName, StringComparison.OrdinalIgnoreCase));
            composed.Add(projection.Alias is null ? source : new ProjectionDefinition(source.Field, projection.Alias));
        }
        return composed;
    }

    private static ConditionDefinition? CombineFilters(ConditionDefinition? previous, ConditionDefinition? next)
        => previous is null ? next
            : next is null ? previous
            : new ConditionDefinition(LogicalOperator.And, previous, next);
}
