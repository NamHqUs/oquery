namespace OQuery.UnitTest.Setup;

using System.Text.Json;

public static class MetadataLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static IReadOnlyCollection<Entity> NorthStarDemoData { get; } = LoadDataSet("northstar-demo");
    public static IReadOnlyCollection<Entity> UnitTestData { get; } = LoadDataSet("unit-test");

    // Mirrors OQuery.UI.Api: every "<dataset>/domains/*.json" is a domain whose entities and relations are resolved
    // per domain. When several domains define the same entity, the last one wins, as in TestBase.
    private static IReadOnlyCollection<Entity> LoadDataSet(string dataSet)
    {
        var domainsFolder = Path.Combine(ResolveFileStorePath(), dataSet, "domains");
        if (!Directory.Exists(domainsFolder))
            throw new DirectoryNotFoundException($"Domain folder '{domainsFolder}' does not exist.");

        return Directory.EnumerateFiles(domainsFolder, "*.json")
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .SelectMany(path => ResolveDomain(ReadDomain(path)))
            .GroupBy(entity => entity.Name, StringComparer.OrdinalIgnoreCase)
            .Select(MergeEntity)
            .ToArray();
    }

    // The same entity can appear in several domains with different relations. Later domains win on name clashes.
    private static Entity MergeEntity(IGrouping<string, Entity> group)
    {
        var latest = group.Last();
        var fields = group.Reverse().SelectMany(entity => entity.Fields)
            .DistinctBy(field => field.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var relations = group.Reverse().SelectMany(entity => entity.Relations ?? [])
            .DistinctBy(relation => relation.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new Entity(latest.Name, fields, latest.DbSchema, latest.DbTable, relations, latest.IsRawSql);
    }

    // FileStorePath is relative to the project folder (as in appsettings.json), so walk up from the output folder
    // until it resolves to an existing directory.
    private static string ResolveFileStorePath()
    {
        var settings = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "appsettings.json")),
            new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        var configured = settings.RootElement.GetProperty("FileStorePath").GetString()
            ?? throw new InvalidDataException("appsettings.json: FileStorePath is required.");

        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.GetFullPath(Path.Combine(directory.FullName, configured));
            if (Directory.Exists(candidate))
                return candidate;
        }

        throw new DirectoryNotFoundException($"FileStorePath '{configured}' was not found above '{AppContext.BaseDirectory}'.");
    }

    private static DomainFile ReadDomain(string path)
        => JsonSerializer.Deserialize<DomainFile>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException($"Domain file '{path}' is empty.");

    private static IEnumerable<Entity> ResolveDomain(DomainFile domain)
    {
        var entities = (domain.Entities ?? []).ToDictionary(
            entity => entity.Name,
            entity => new Entity(
                entity.Name,
                (entity.Fields ?? []).Select(field => new Field(field.Name, field.DbColumn, field.DataType, field.IsRawSql)).ToList(),
                entity.DbSchema,
                entity.DbTable ?? entity.RawSql,
                [],
                entity.IsRawSql),
            StringComparer.OrdinalIgnoreCase);

        foreach (var relation in domain.Relations ?? [])
        {
            if (!entities.TryGetValue(relation.SourceEntity, out var source) || !entities.TryGetValue(relation.TargetEntity, out var target))
                throw new InvalidDataException($"Relation '{relation.SourceRelationName}' references an entity that is not in the domain.");

            var lookupKeys = relation.SourceFields.Zip(relation.TargetFields, (sourceField, targetField) => new RelationItem(sourceField, targetField)).ToList();
            var collectionKeys = relation.TargetFields.Zip(relation.SourceFields, (targetField, sourceField) => new RelationItem(targetField, sourceField)).ToList();

            source.Relations!.Add(new Relation(relation.SourceRelationName, target.Name, RelationType.Lookup, lookupKeys));
            target.Relations!.Add(new Relation(relation.TargetRelationName, source.Name, RelationType.Collection, collectionKeys));
        }

        return entities.Values;
    }

    private sealed record DomainFile(List<EntityFile>? Entities, List<RelationFile>? Relations);

    private sealed record EntityFile(string Name, List<FieldFile>? Fields, string? DbSchema, string? DbTable, string? RawSql, bool IsRawSql);

    private sealed record FieldFile(string Name, string? DbColumn, DataType DataType, bool IsRawSql);

    private sealed record RelationFile(
        string SourceEntity,
        string SourceRelationName,
        List<string> SourceFields,
        string TargetEntity,
        string TargetRelationName,
        List<string> TargetFields);
}
