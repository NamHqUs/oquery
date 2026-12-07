#pragma warning disable IDE0130
namespace OQuery;
#pragma warning restore IDE0130

public record InsertStatement
{
    public string Entity { get; }
    public List<string> Fields { get; init; } = [];
    public List<object[]> Values { get; init; } = [];
    public InsertStatement(string entity)
    {
        Entity = entity;
    }
}

public record InsertResult(
    List<Dictionary<string, object>> Ids);

