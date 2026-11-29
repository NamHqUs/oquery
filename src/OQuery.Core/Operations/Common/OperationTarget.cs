using OQuery;

namespace OQuery.Operations.Common;

/// <summary>
/// The entity whose rows a write operation changes, resolved from field paths
/// relative to the query root. Root fields target the root; a single relation hop
/// (for example <c>Members.Salary</c>) targets the related entity.
/// </summary>
internal sealed record OperationTarget(
    IEntity Entity,
    string? RelationPath,
    IReadOnlyList<string> KeyFields,
    IReadOnlyDictionary<string, Field> Fields)
{
    /// <summary>Key field paths as seen from the query root, e.g. <c>Members.Id</c>.</summary>
    public IReadOnlyList<string> KeyPaths { get; } = KeyFields
        .Select(key => RelationPath is null ? key : $"{RelationPath}.{key}")
        .ToArray();

    public static OperationTarget Resolve(
        IMetadataProvider metaProvider,
        IEntity root,
        IReadOnlyCollection<string> fieldPaths)
    {
        if (fieldPaths.Count == 0)
            throw new ArgumentException("At least one field is required.", nameof(fieldPaths));

        var relationPaths = fieldPaths
            .Select(SplitPath)
            .Select(parts => parts.RelationPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (relationPaths.Length != 1)
            throw new ArgumentException(
                "All fields in one write operation must belong to the same entity.",
                nameof(fieldPaths));

        var relationPath = relationPaths[0];
        if (relationPath?.Contains('.') == true)
            throw new NotSupportedException(
                $"Write operations support root fields or one relation hop; '{relationPath}' is deeper.");

        IEntity entity = root;
        if (relationPath is not null)
        {
            var relation = root.GetRelation(relationPath);
            entity = metaProvider.GetEntity(relation.RefEntity);
        }

        var fields = fieldPaths.ToDictionary(
            path => path,
            path => metaProvider.GetField(entity, SplitPath(path).FieldName),
            StringComparer.OrdinalIgnoreCase);

        return new OperationTarget(entity, relationPath, ResolveKeyFields(metaProvider, entity), fields);
    }

    private static IReadOnlyList<string> ResolveKeyFields(IMetadataProvider metaProvider, IEntity entity)
    {
        if (entity is Entity { PrimaryKey: { Count: > 0 } primaryKey })
            return primaryKey;

        var hasIdField = metaProvider.GetFields(entity)
            .Any(field => string.Equals(field.Name, "Id", StringComparison.OrdinalIgnoreCase));
        if (hasIdField)
            return ["Id"];

        throw new InvalidOperationException(
            $"Entity '{entity.Name}' needs a PrimaryKey (or an 'Id' field) before rows can be updated.");
    }

    private static (string? RelationPath, string FieldName) SplitPath(string path)
    {
        var index = path.LastIndexOf('.');
        return index < 0
            ? (null, path)
            : (path[..index], path[(index + 1)..]);
    }
}
