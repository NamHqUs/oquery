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
    bool IsCollection,
    IReadOnlyList<string> KeyFields,
    IReadOnlyDictionary<string, Field> Fields)
{
    /// <summary>Key field paths as seen from the query root, e.g. <c>Members.Id</c>.</summary>
    public IReadOnlyList<string> KeyPaths { get; } = KeyFields
        .Select(key => RelationPath is null ? key : $"{RelationPath}.{key}")
        .ToArray();

    /// <summary>
    /// Groups the field paths by relation path, one target per entity. A single write can
    /// therefore change the root and several related entities.
    /// </summary>
    public static IReadOnlyList<OperationTarget> ResolveAll(
        IMetadataProvider metaProvider,
        IEntity root,
        IReadOnlyCollection<string> fieldPaths)
    {
        if (fieldPaths.Count == 0)
            throw new ArgumentException("At least one field is required.", nameof(fieldPaths));

        return fieldPaths
            .GroupBy(path => SplitPath(path).RelationPath, StringComparer.OrdinalIgnoreCase)
            .Select(group => ResolveOne(metaProvider, root, group.Key, group.ToArray()))
            .ToArray();
    }

    private static OperationTarget ResolveOne(
        IMetadataProvider metaProvider,
        IEntity root,
        string? relationPath,
        IReadOnlyCollection<string> fieldPaths)
    {
        if (relationPath?.Contains('.') == true)
            throw new NotSupportedException(
                $"Write operations support root fields or one relation hop; '{relationPath}' is deeper.");

        IEntity entity = root;
        var isCollection = false;
        if (relationPath is not null)
        {
            var relation = root.GetRelation(relationPath);
            entity = metaProvider.GetEntity(relation.RefEntity);
            isCollection = relation.Type == RelationType.Collection;
        }

        var fields = fieldPaths.ToDictionary(
            path => path,
            path => metaProvider.GetField(entity, SplitPath(path).FieldName),
            StringComparer.OrdinalIgnoreCase);

        return new OperationTarget(entity, relationPath, isCollection, ResolveKeyFields(metaProvider, entity), fields);
    }

    public static IReadOnlyList<string> ResolveKeyFields(IMetadataProvider metaProvider, IEntity entity)
    {
        if (entity is Entity { PrimaryKey: { Count: > 0 } primaryKey })
            return primaryKey;

        var hasIdField = metaProvider.GetFields(entity)
            .Any(field => string.Equals(field.Name, "Id", StringComparison.OrdinalIgnoreCase));
        if (hasIdField)
            return ["Id"];

        throw new InvalidOperationException(
            $"Entity '{entity.Name}' needs a PrimaryKey (or an 'Id' field) before its rows can be written.");
    }

    private static (string? RelationPath, string FieldName) SplitPath(string path)
    {
        var index = path.LastIndexOf('.');
        return index < 0
            ? (null, path)
            : (path[..index], path[(index + 1)..]);
    }
}
