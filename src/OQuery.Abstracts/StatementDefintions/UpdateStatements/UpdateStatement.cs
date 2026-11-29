#pragma warning disable IDE0130
namespace OQuery;
#pragma warning restore IDE0130

/// <summary>
/// An OQuery Update statement: the rows selected by Filter/Joins/Contexts receive the Update values.
/// </summary>
public record UpdateStatement
{
    public string Entity { get; }
    public ConditionDefinition? Filter { get; init; } = null;
    public List<JoinDefinition>? Joins { get; init; } = null;
    public Dictionary<string, QueryStatementBase>? Contexts { get; init; } = null;
    /// <summary>Field values from the Update clause, keyed by field name.</summary>
    public Dictionary<string, object?> Update { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public UpdateStatement(string entity)
    {
        Entity = entity;
    }

    /// <summary>The row selection of this update, without its assignments.</summary>
    public QueryStatement ToSelection() => new(Entity)
    {
        Filter = Filter,
        Joins = Joins,
        Contexts = Contexts ?? new(StringComparer.OrdinalIgnoreCase)
    };
}
