using OQuery.Compilation.Models;

namespace OQuery.Operations.Modify;

/// <summary>
/// Compiled write: a count of the target rows (used for the multi-row confirmation
/// gate) and the statement that changes them. Both share the same parameters.
/// </summary>
internal sealed record ModifyPlan(
    string CountSql,
    string StatementSql,
    IReadOnlyList<DbParameter> Parameters);

/// <summary>A single SET assignment: the quoted target column and its parameter placeholder.</summary>
internal sealed record ModifyAssignment(string ColumnSql, string ValueSql);
