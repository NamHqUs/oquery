namespace OQuery;

/// <summary>
/// One relation as declared in a domain: two entities joined by matching field lists.
/// </summary>
public sealed record RelationDefinition(
    string SourceEntity,
    IReadOnlyList<string> SourceFields,
    string SourceRelationName,
    string TargetEntity,
    IReadOnlyList<string> TargetFields,
    string TargetRelationName);

/// <summary>
/// The one place that decides relation roles. The side that holds the foreign key gets a
/// <see cref="RelationType.Lookup"/> (many-to-one: each row points to one parent). The referenced side gets a
/// <see cref="RelationType.Collection"/> (one-to-many: one row has many rows that point to it).
/// A side is the referenced side when its fields are the entity's key. Every feature that needs a lookup or a
/// collection reads these roles; none may infer them from the order of the declaration.
/// </summary>
public static class RelationClassifier
{
    public static void Apply(IReadOnlyDictionary<string, Entity> entities, IEnumerable<RelationDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(entities);
        ArgumentNullException.ThrowIfNull(definitions);

        foreach (var definition in definitions)
        {
            if (!entities.TryGetValue(definition.SourceEntity, out var source) || !entities.TryGetValue(definition.TargetEntity, out var target))
                throw new ArgumentException($"Relation '{definition.SourceRelationName}' references an entity that is not in the domain.", nameof(definitions));

            // A side is the referenced (key) side when its fields are its entity's key. If only the source side is the key,
            // the relation is stored the other way round and the target side holds the foreign key.
            var sourceIsKey = IsKey(source, definition.SourceFields);
            var targetIsKey = IsKey(target, definition.TargetFields);
            var flip = sourceIsKey && !targetIsKey;

            var (holder, holderFields, holderRelation, referenced, referencedFields, referencedRelation) = flip
                ? (target, definition.TargetFields, definition.TargetRelationName, source, definition.SourceFields, definition.SourceRelationName)
                : (source, definition.SourceFields, definition.SourceRelationName, target, definition.TargetFields, definition.TargetRelationName);

            var lookupKeys = holderFields.Zip(referencedFields, (holderField, referencedField) => new RelationItem(holderField, referencedField)).ToList();
            var collectionKeys = referencedFields.Zip(holderFields, (referencedField, holderField) => new RelationItem(referencedField, holderField)).ToList();

            holder.Relations!.Add(new Relation(holderRelation, referenced.Name, RelationType.Lookup, lookupKeys));
            referenced.Relations!.Add(new Relation(referencedRelation, holder.Name, RelationType.Collection, collectionKeys));
        }
    }

    // A row is identified by its "Id" field when no key is declared; the same fallback applies to every caller.
    private static bool IsKey(Entity entity, IReadOnlyList<string> fields)
        => fields.Count == 1
            && string.Equals(fields[0], "Id", StringComparison.OrdinalIgnoreCase)
            && entity.Fields.Any(field => string.Equals(field.Name, "Id", StringComparison.OrdinalIgnoreCase));
}
