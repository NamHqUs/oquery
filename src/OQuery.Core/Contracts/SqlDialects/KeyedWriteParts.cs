#pragma warning disable IDE0130
namespace OQuery;
#pragma warning restore IDE0130

/// <summary>
/// The pieces of a key-matched write. The dialect decides how they are assembled into a statement.
/// </summary>
/// <param name="CtePrefix">WITH clause that must precede the write; empty when CTEs are inlined.</param>
/// <param name="Target">Quoted target table.</param>
/// <param name="Assignments">Rendered SET list (for UPDATE).</param>
/// <param name="KeySubquery">SELECT that returns the matching key columns.</param>
/// <param name="KeyAlias">Quoted alias of the key subquery.</param>
/// <param name="KeyCondition">Predicate that joins the key alias to the target.</param>
public sealed record KeyedWriteParts(
    string CtePrefix,
    string Target,
    string Assignments,
    string KeySubquery,
    string KeyAlias,
    string KeyCondition);
