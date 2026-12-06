using System.Text.Json;

#pragma warning disable IDE0130
namespace OQuery;
#pragma warning restore IDE0130


/// <summary>
/// An OQuery Delete statement: the rows selected by Filter/Joins/Contexts/Sorts/Skip/Take are removed.
/// <see cref="Cascade"/> also removes the rows of collection relations under them; <see cref="Confirm"/>
/// removes the rows without a preview.
/// </summary>
public record DeleteStatement : QueryStatementBase
{
    public Dictionary<string, QueryStatementBase>? Contexts { get; init; } = null;
    public bool Cascade { get; init; } = false;
    public bool Confirm { get; init; } = false;

    public DeleteStatement(string entity) : base(entity)
    {
    }

    /// <summary>The row selection of this delete, without its options. The projection stays, so Where can use its aliases.</summary>
    public QueryStatement ToSelection() => new(Entity)
    {
        Projections = Projections,
        Filter = Filter,
        Sorts = Sorts,
        Joins = Joins,
        Skip = Skip,
        Take = Take,
        Contexts = Contexts ?? new(StringComparer.OrdinalIgnoreCase)
    };
}

/// <summary>The grid request that identifies the rows to preview or delete, by key value.</summary>
public sealed record DeleteStament(
    string ProjectId,
    string DomainId,
    string EntityName,
    IReadOnlyList<IReadOnlyDictionary<string, JsonElement?>> Rows);
