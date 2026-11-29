namespace OQuery.Operations.Modify;

/// <summary>
/// Raised when an update needs confirmation (no Where clause, or a collection relation is changed)
/// and the caller has not confirmed it. Nothing is changed when this is thrown.
/// </summary>
public sealed class UpdateConfirmationRequiredException(IReadOnlyList<string> reasons)
    : Exception($"This update needs confirmation: {string.Join(" ", reasons)} Pass confirmMultipleRows: true to continue.")
{
    public IReadOnlyList<string> Reasons { get; } = reasons;
}
