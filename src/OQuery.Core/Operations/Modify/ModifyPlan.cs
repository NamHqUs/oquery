using OQuery.Compilation.Models;

namespace OQuery.Operations.Modify;

/// <summary>
/// Compiled write for one target entity: the statement that changes its rows, its own
/// parameters, and the reasons it needs confirmation (empty when none).
/// </summary>
internal sealed record ModifyPlan(
    string Target,
    string StatementSql,
    IReadOnlyList<DbParameter> Parameters,
    IReadOnlyList<string> ConfirmationReasons);

/// <summary>A single SET assignment: the quoted target column and its parameter placeholder.</summary>
internal sealed record ModifyAssignment(string ColumnSql, string ValueSql);
