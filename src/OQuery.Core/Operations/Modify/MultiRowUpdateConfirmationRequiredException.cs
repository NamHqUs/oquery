namespace OQuery.Operations.Modify;

/// <summary>
/// Raised when an update would change more than one row and the caller has not confirmed it.
/// </summary>
public sealed class MultiRowUpdateConfirmationRequiredException(long rowCount)
    : InvalidOperationException(
        $"This update would change {rowCount} rows. Pass confirmMultipleRows: true to continue.")
{
    public long RowCount { get; } = rowCount;
}
