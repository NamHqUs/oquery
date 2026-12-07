using OQuery.QueryBuilderDto.Parsers;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using OQuery.QueryDefinitions.Parsers.JsonConverters;

namespace OQuery.QueryDefinitions.Parsers;

/// <summary>Parses and configures JSON query-definition serialization.</summary>
public static class QueryDefinitionJsonParser
{
    public static JsonSerializerOptions CreateSerializerOptions(bool writeIndented = false)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = writeIndented
        };
        options.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        Configure(options);
        return options;
    }

    public static void Configure(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.PropertyNamingPolicy ??= JsonNamingPolicy.CamelCase;
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        if (!options.Converters.Any(converter => converter is JsonStringEnumConverter))
        {
            options.Converters.Add(
                new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        }
        AddConverter<FieldDefinitionJsonConverter>(options);
        AddConverter<ConditionJsonConverter>(options);
        AddConverter<ConditionDefinitionJsonConverter>(options);
        AddConverter<ConditionStatementDefinitionJsonConverter>(options);
        AddConverter<ProjectionDefinitionJsonConverter>(options);
        options.TypeInfoResolver = (options.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver())
            .WithAddedModifier(typeInfo =>
            {
                if (typeInfo.Type == typeof(QueryStatement) ||
                    typeInfo.Type == typeof(QueryStatementBase))
                {
                    var projectionName = options.PropertyNamingPolicy?.ConvertName(nameof(QueryStatementBase.Projections))
                        ?? nameof(QueryStatementBase.Projections);
                    foreach (var property in typeInfo.Properties)
                        if (property.Name == projectionName)
                            property.Name = "projection";
                }

                if (typeInfo.Type != typeof(JoinDefinition))
                    return;
                var joinTypeName = options.PropertyNamingPolicy?.ConvertName(nameof(JoinDefinition.JoinType))
                    ?? nameof(JoinDefinition.JoinType);
                foreach (var property in typeInfo.Properties)
                    if (property.Name == joinTypeName)
                        property.ShouldSerialize = (_, _) => true;
            });
    }

    private static void AddConverter<TConverter>(JsonSerializerOptions options)
        where TConverter : JsonConverter, new()
    {
        if (!options.Converters.Any(converter => converter is TConverter))
            options.Converters.Add(new TConverter());
    }


    public static void ValidateContextReferences(QueryStatement definition, Func<string, bool>? isEntityName = null)
    {
        ArgumentNullException.ThrowIfNull(definition);

        ValidateContextReferences(
            definition,
            definition.Contexts?.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase)
                ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            isEntityName);
    }

    private static void ValidateContextReferences(
        QueryStatement definition,
        HashSet<string> availableContexts,
        Func<string, bool>? isEntityName = null)
    {
        foreach (var relation in definition.Joins ?? [])
        {
            if (!availableContexts.Contains(relation.RefContext) && isEntityName?.Invoke(relation.RefContext) != true)
                throw new FormatException(
                    $"Query relation references unknown context [{relation.RefContext}].");
        }

        foreach (var (name, context) in definition.Contexts ?? [])
        {
            var nestedAvailableContexts = new HashSet<string>(
                availableContexts,
                StringComparer.OrdinalIgnoreCase)
            {
                name
            };
            if (context is QueryStatement nested)
            {
                if (nested.Contexts is not null)
                    foreach (var nestedName in nested.Contexts.Keys)
                        nestedAvailableContexts.Add(nestedName);
                ValidateContextReferences(nested, nestedAvailableContexts, isEntityName);
            }
        }
    }

    private static string Required(string? value, string message)
        => !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new FormatException(message);

    public static QueryStatement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return ParseJsonDefinition(document.RootElement);
    }

    private static QueryStatement ParseJsonDefinition(
        JsonElement root,
        IReadOnlySet<string>? inheritedContexts = null)
    {
        var projections = ReadProjections(root);

        var result = new QueryStatement(
            Required(
                TryGetProperty(root, "entity", out var entity) ? entity.GetString() : null,
                "The entity value cannot be null."))
        {
            Projections = projections,
            Filter = ReadFilter(root),
            Sorts = ReadSorts(root),
            IsDistinct = ReadBool(root, "isDistinct"),
            Take = ReadInt(root, "take"),
            Skip = ReadInt(root, "skip"),
            Joins = [],
            Stages = ReadStages(root),
        };
        var availableContexts = inheritedContexts is null
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(inheritedContexts, StringComparer.OrdinalIgnoreCase);
        if (TryGetProperty(root, "contexts", out var contextsElement))
        {
            if (contextsElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var context in contextsElement.EnumerateObject())
                    availableContexts.Add(context.Name);
                foreach (var context in contextsElement.EnumerateObject())
                    result.Contexts![context.Name] = ParseJsonDefinition(context.Value, availableContexts);
            }
            else if (contextsElement.ValueKind == JsonValueKind.Array)
            {
                var contextElements = contextsElement.EnumerateArray().ToArray();
                var contextNames = contextElements.Select(GetContextName).ToArray();
                foreach (var name in contextNames)
                    availableContexts.Add(name);

                foreach (var (context, name) in contextElements.Zip(contextNames))
                {
                    var queryElement = TryGetProperty(context, "query", out var nested)
                        ? nested
                        : context;
                    var contextQuery = ParseJsonDefinition(queryElement, availableContexts);
                    result.Contexts![name] = contextQuery;
                    result.Joins!.Add(new JoinDefinition(
                        name,
                        TryGetProperty(context, "alias", out var alias) ? alias.GetString() : null,
                        TryGetProperty(context, "condition", out var condition) ? ParseJsonCondition(condition) : null,
                        TryGetProperty(context, "joinType", out var join) ? ParseJoinType(join) : QueryJoinType.Left));
                }
            }
            else throw new JsonException("The contexts value must be an object or array.");

            ValidateContextReferences(result, availableContexts);
        }
        if ((TryGetProperty(root, "relations", out var relations) ||
             TryGetProperty(root, "joins", out relations)) &&
            relations.ValueKind == JsonValueKind.Array)
            foreach (var relation in relations.EnumerateArray())
                result.Joins!.Add(ParseJsonRelation(relation));
        ValidateContextReferences(result, availableContexts);
        FlattenContexts(result.Contexts!);
        ValidateContextReferences(result, availableContexts);
        return result;
    }

    private static List<ProjectionDefinition> ReadProjections(JsonElement element)
    {
        var projectionElement = TryGetProperty(element, "projection", out var projection)
            || TryGetProperty(element, "projections", out projection)
            ? projection
            : (JsonElement?)null;
        if (projectionElement is not { } projectionValue)
            return [];
        if (projectionValue.ValueKind != JsonValueKind.Array)
            throw new JsonException("The projection value must be an array.");

        return projectionValue.EnumerateArray()
            .Select(field => JsonSerializer.Deserialize<ProjectionDefinition>(
                field.GetRawText(),
                QueryDefinitionJsonParser.CreateSerializerOptions())
                ?? throw new JsonException("A projection field cannot be null."))
            .ToList();
    }

    private static ConditionDefinition? ReadFilter(JsonElement element)
        => TryGetProperty(element, "filter", out var filter)
            ? filter.ValueKind == JsonValueKind.String
                ? ConditionDefinitionParser.Parse(filter.GetString() ?? string.Empty)
                : JsonSerializer.Deserialize<ConditionDefinition>(
                    filter,
                    QueryDefinitionJsonParser.CreateSerializerOptions())
            : null;

    private static List<SortDefinition> ReadSorts(JsonElement element)
        => TryGetProperty(element, "sorts", out var sorts) && sorts.ValueKind != JsonValueKind.Null
            ? sorts.EnumerateArray().Select(ParseSort).ToList()
            : [];

    private static bool ReadBool(JsonElement element, string name)
        => TryGetProperty(element, name, out var value) && value.ValueKind == JsonValueKind.True;

    private static List<QueryStageStatement>? ReadStages(JsonElement root)
    {
        if (!TryGetProperty(root, "stages", out var stages) || stages.ValueKind != JsonValueKind.Array)
            return null;
        return stages.EnumerateArray().Select(ParseStage).ToList();
    }

    private static QueryStageStatement ParseStage(JsonElement element)
        => new()
        {
            Projections = ReadProjections(element),
            Filter = ReadFilter(element),
            Sorts = ReadSorts(element),
            IsDistinct = ReadBool(element, "isDistinct"),
            Take = ReadInt(element, "take"),
            Skip = ReadInt(element, "skip"),
        };

    private static string GetContextName(JsonElement context)
    {
        var name = TryGetProperty(context, "name", out var nameElement)
            ? nameElement.GetString()
            : TryGetProperty(context, "alias", out var aliasElement) ? aliasElement.GetString() : null;
        return !string.IsNullOrWhiteSpace(name)
            ? name
            : throw new JsonException("A query context requires a name.");
    }

    private static void FlattenContexts(Dictionary<string, QueryStatementBase> contexts)
    {
        foreach (var context in contexts.Values.ToArray())
        {
            if (context is not QueryStatement query || query.Contexts is not { Count: > 0 })
                continue;
            var children = query.Contexts.ToArray();
            query.Contexts.Clear();
            foreach (var child in children)
            {
                contexts.TryAdd(child.Key, child.Value);
                FlattenContextInto(contexts, child.Value);
            }
        }
    }

    private static void FlattenContextInto(
        Dictionary<string, QueryStatementBase> destination,
        QueryStatementBase context)
    {
        if (context is not QueryStatement query || query.Contexts is not { Count: > 0 })
            return;
        var children = query.Contexts.ToArray();
        query.Contexts.Clear();
        foreach (var child in children)
        {
            destination.TryAdd(child.Key, child.Value);
            FlattenContextInto(destination, child.Value);
        }
    }

    private static IConditionDefintion? ParseJsonCondition(JsonElement element) =>
        element.ValueKind == JsonValueKind.String
            ? ConditionDefinitionParser.ParseJoinCondition(element.GetString())
            : element.ValueKind == JsonValueKind.Null ? null :
            JsonSerializer.Deserialize<IConditionDefintion>(
                element,
                QueryDefinitionJsonParser.CreateSerializerOptions());

    private static JoinDefinition ParseJsonRelation(JsonElement element) =>
        new(
            Required(TryGetProperty(element, "refContext", out var reference) ? reference.GetString() : null,
                "A query relation requires a referenced context."),
            TryGetProperty(element, "alias", out var alias) ? alias.GetString() : null,
            TryGetProperty(element, "condition", out var condition) ? ParseJsonCondition(condition) : null,
            TryGetProperty(element, "joinType", out var join)
                ? join.ValueKind == JsonValueKind.Null ? null : ParseJoinType(join)
                : QueryJoinType.Left);

    private static QueryJoinType ParseJoinType(JsonElement element)
        => element.ValueKind switch
        {
            JsonValueKind.Number when element.TryGetInt32(out var value) &&
                Enum.IsDefined(typeof(QueryJoinType), value) => (QueryJoinType)value,
            JsonValueKind.String when Enum.TryParse<QueryJoinType>(
                element.GetString(), true, out var value) => value,
            _ => throw new JsonException("A query context join type is invalid.")
        };

    public static IFieldDefinition ParseField(string plainText) => FieldDefinitionParser.Parse(plainText);
    public static IFieldDefinition[] ParseExpression(string plainText) => FieldDefinitionParser.ParseExpression(plainText);
    public static List<ProjectionDefinition> ParseProjection(string plainText) => ProjectionDefinitionParser.Parse(plainText);
    public static ConditionDefinition? ParseFilter(string plainText) => ConditionDefinitionParser.Parse(plainText);
    public static IConditionDefintion? ParseJoinCondition(string plainText)
        => ConditionDefinitionParser.ParseJoinCondition(plainText);
    public static List<SortDefinition> ParseSorts(string plainText) => SortDefinitionParser.Parse(plainText);

    private static SortDefinition ParseSort(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            var value = element.GetString()
                ?? throw new JsonException("A sort cannot be null.");
            var descending = value.StartsWith("-", StringComparison.Ordinal);
            var fieldText = descending ? value[1..] : value;

            return new SortDefinition(
                FieldDefinitionParser.Parse(fieldText),
                descending ? QuerySortDirection.Descending : QuerySortDirection.Ascending);
        }

        if (element.ValueKind != JsonValueKind.Object)
            throw new JsonException("A sort must be a string or an object.");

        var field = TryGetProperty(element, "field", out var fieldElement)
            ? ProjectionDefinitionJsonConverter.ParseField(fieldElement)
            : throw new JsonException("A sort requires a field expression.");
        var direction = !TryGetProperty(element, "direction", out var directionElement)
            ? QuerySortDirection.Ascending
            : ParseSortDirection(directionElement);

        return new SortDefinition(field, direction);
    }

    private static QuerySortDirection ParseSortDirection(JsonElement element)
        => element.ValueKind switch
        {
            JsonValueKind.Number when element.TryGetInt32(out var value) &&
                Enum.IsDefined(typeof(QuerySortDirection), value) => (QuerySortDirection)value,
            JsonValueKind.String when Enum.TryParse<QuerySortDirection>(
                element.GetString(), true, out var value) => value,
            _ => throw new JsonException("A sort direction is invalid.")
        };

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
        => element.TryGetProperty(name, out value) ||
            element.TryGetProperty(char.ToUpperInvariant(name[0]) + name[1..], out value);

    private static int? ReadInt(JsonElement root, string name)
    {
        if (!TryGetProperty(root, name, out var element) || element.ValueKind == JsonValueKind.Null)
            return null;
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out var value))
            throw new JsonException($"The {name} value must be an integer or null.");
        return value;
    }

}
