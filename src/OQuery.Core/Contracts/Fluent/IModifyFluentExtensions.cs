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

    private static OQueryProvider GetModifyProvider(IOQueryProvider provider)
        => provider as OQueryProvider
            ?? throw new NotSupportedException(
                $"The query provider [{provider.GetType().FullName}] does not support write operations.");
}
