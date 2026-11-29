using OQuery.Operations.Read;

#pragma warning disable IDE0130
namespace OQuery;
#pragma warning restore IDE0130
public static partial class FluentQueryExtensions
{
    /// <summary>
    /// Updates the rows selected by the query's Where and returns the affected row count.
    /// If more than one row would change, <paramref name="confirmMultipleRows"/> must be true.
    /// </summary>
    public static int Update(
        this IOQuery source,
        IReadOnlyDictionary<string, object?> values,
        bool confirmMultipleRows = false)
        => GetModifyProvider(source.Provider).ExecuteUpdate(source.Expression, values, confirmMultipleRows);

    /// <summary>Returns the UPDATE statement that <see cref="Update"/> would run, without executing it.</summary>
    public static string ToUpdateSql(this IOQuery source, IReadOnlyDictionary<string, object?> values)
        => GetModifyProvider(source.Provider).ToUpdateSql(source.Expression, values);

    private static OQueryProvider GetModifyProvider(IOQueryProvider provider)
        => provider as OQueryProvider
            ?? throw new NotSupportedException(
                $"The query provider [{provider.GetType().FullName}] does not support write operations.");
}
