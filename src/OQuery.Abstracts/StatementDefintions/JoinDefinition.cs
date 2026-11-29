#pragma warning disable IDE0130
namespace OQuery;

public enum QueryJoinType { Inner, Left, Right, Full }

public sealed record JoinDefinition(
    string RefContext,
    string? Alias = null,
    IConditionDefintion? Condition = null,
    QueryJoinType? JoinType = QueryJoinType.Left);
