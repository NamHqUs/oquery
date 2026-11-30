using OQuery.Operations.Read;

#pragma warning disable IDE0130
namespace OQuery;
#pragma warning restore IDE0130
public static partial class FluentQueryExtensions
{
    /// <summary>
    /// Updates the rows selected by the query's Where, in one transaction, and returns the affected row count.
    /// Values can target the root and related entities. If the update has no Where or changes a collection
    /// relation, <paramref name="confirmMultipleRows"/> must be true; otherwise it throws
    /// <see cref="OQuery.Operations.Modify.UpdateConfirmationRequiredException"/> and changes nothing.
    /// </summary>
    public static int Update(
        this IOQuery source,
        IReadOnlyDictionary<string, object?> values,
        bool confirmMultipleRows = false)
        => GetModifyProvider(source.Provider).ExecuteUpdate(source.Expression, values, confirmMultipleRows);

    /// <summary>Returns the UPDATE statements that <see cref="Update"/> would run, without executing them.</summary>
    public static string ToUpdateSql(this IOQuery source, IReadOnlyDictionary<string, object?> values)
        => GetModifyProvider(source.Provider).ToUpdateSql(source.Expression, values);

    /// <summary>
    /// Runs several updates in one transaction, in order. Each item has its own Where and assignments, and all
    /// items must target the same root entity. Returns the affected row count of each item. If any item needs
    /// confirmation and <paramref name="confirmMultipleRows"/> is false, nothing is changed.
    /// </summary>
    public static IReadOnlyList<int> UpdateBatch(
        IReadOnlyList<(IOQuery Query, IReadOnlyDictionary<string, object?> Values)> updates,
        bool confirmMultipleRows = false,
        Action<IReadOnlyList<int>>? verify = null)
    {
        if (updates.Count == 0)
            return [];

        var provider = GetModifyProvider(updates[0].Query.Provider);
        if (updates.Any(update => GetModifyProvider(update.Query.Provider).RootEntityName != provider.RootEntityName))
            throw new NotSupportedException("All updates in one batch must target the same root entity.");

        return provider.ExecuteUpdates(
            updates.Select(update => (update.Query.Expression, update.Values)).ToList(),
            confirmMultipleRows,
            verify);
    }

    private static OQueryProvider GetModifyProvider(IOQueryProvider provider)
        => provider as OQueryProvider
            ?? throw new NotSupportedException(
                $"The query provider [{provider.GetType().FullName}] does not support write operations.");
}
