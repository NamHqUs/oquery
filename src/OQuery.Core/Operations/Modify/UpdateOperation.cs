using OQuery.Compilation;
using OQuery.Operations.Common;

namespace OQuery.Operations.Modify;

/// <summary>
/// <c>UPDATE target SET col = @p ... WHERE EXISTS (matching keys from the Where query)</c>.
/// Root fields target the root entity; <c>Relation.Field</c> targets the related entity.
/// </summary>
internal sealed class UpdateOperation(
    IMetadataProvider metaProvider,
    IFunctionProvider functionProvider,
    ISqlDialect sqlDialect)
    : ModifyOperation(metaProvider, functionProvider, sqlDialect)
{
    public override string Name => "Update";

    protected override IReadOnlyCollection<string> FieldPaths(IReadOnlyDictionary<string, object?> input)
    {
        if (input.Count == 0)
            throw new ArgumentException("Update requires at least one field value.", nameof(input));

        return input.Keys.ToArray();
    }

    protected override IReadOnlyList<ModifyAssignment> BuildAssignments(
        QueryCompilationResolver resolver,
        OperationTarget target,
        IReadOnlyDictionary<string, object?> input)
        => input
            .Select(pair => new ModifyAssignment(
                QuoteColumn(target.Fields[pair.Key]),
                resolver.AddDbParameter(pair.Value, forceParameter: true)))
            .ToArray();

    protected override string RenderStatement(
        string targetTable,
        IReadOnlyList<ModifyAssignment> assignments,
        string keyMatch)
        => $"UPDATE {targetTable}\nSET {string.Join(", ", assignments.Select(assignment => $"{assignment.ColumnSql} = {assignment.ValueSql}"))}\nWHERE {keyMatch}";
}
