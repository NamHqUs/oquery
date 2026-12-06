#pragma warning disable IDE0130
namespace OQuery;
#pragma warning restore IDE0130

// The cascade of a delete preview, root first. Rows are the real records that the delete will remove.
public sealed record DeleteResultPreview(
    IReadOnlyList<DeleteResultEntity> Entities,
    int TotalRows,
    IReadOnlyList<DeleteResultNode> Tree);

// The records one entity loses to the cascade (repeated and cycle occurrences are not counted). Columns are the entity's
// fields, in order, so a preview can show every record without another request.
public sealed record DeleteResultEntity(string EntityName, int Count, IReadOnlyList<string> Columns);

// One occurrence of a record in the delete tree. Id identifies the record (entity and primary key), so a repeated
// occurrence has the same Id as the occurrence that is expanded. Relation is the collection that reached it (null for a selected row).
// Key holds the primary-key values by field name, and Values holds every field of the record. Status: "new" (deleted with its parent), "repeated" (already in the tree on another path), "cycle" (its own ancestor).
public sealed record DeleteResultNode(
    string Id,
    string EntityName,
    string? Relation,
    IReadOnlyDictionary<string, string?> Key,
    IReadOnlyDictionary<string, string?> Values,
    string Status,
    IReadOnlyList<DeleteResultNode> Children);

public sealed record DeleteResultResponse(int DeletedRows);
