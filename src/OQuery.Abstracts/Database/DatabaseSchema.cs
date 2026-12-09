#nullable enable
namespace OQuery;

public sealed record DatabaseSchema(
    IReadOnlyList<DatabaseTable> Tables,
    IReadOnlyList<DatabaseRelationship> Relationships,
    IReadOnlyList<DatabaseTable> Views);

public sealed record DatabaseTable(
    string Schema,
    string Name,
    IReadOnlyList<DatabaseColumn> Columns);

public sealed record DatabaseColumn(
    string Name,
    string DataType,
    bool IsPrimaryKey,
    bool IsNullable,
    string? DefaultExpression = null,
    bool IsIdentity = false);

public sealed record DatabaseRelationship(
    string Name,
    string SourceSchema,
    string SourceTable,
    IReadOnlyList<string> SourceColumns,
    string TargetSchema,
    string TargetTable,
    IReadOnlyList<string> TargetColumns,
    bool IsUnique);
