using OQuery.Compilation;
using OQuery.Compilation.Expressions;
using OQuery.Compilation.Models;
using OQuery.Compilation.Visitors;
using OQuery.Operations.Common;
using System.Linq.Expressions;

namespace OQuery.Operations.Modify;

/// <summary>
/// Shared write pipeline: resolve the target, select its keys through the query's Where,
/// and render a count plus one statement. Derived operations (Update now; Delete and Create
/// later) override only the field paths, assignments, and statement text.
/// </summary>
internal abstract class ModifyOperation(
    IMetadataProvider metaProvider,
    IFunctionProvider functionProvider,
    ISqlDialect sqlDialect)
{
    protected IMetadataProvider MetaProvider { get; } = metaProvider;
    protected ISqlDialect SqlDialect { get; } = sqlDialect;

    /// <summary>Operation name used in error messages, e.g. "Update".</summary>
    public abstract string Name { get; }

    protected abstract IReadOnlyCollection<string> FieldPaths(IReadOnlyDictionary<string, object?> input);

    protected abstract IReadOnlyList<ModifyAssignment> BuildAssignments(
        QueryCompilationResolver resolver,
        OperationTarget target,
        IReadOnlyDictionary<string, object?> input);

    protected abstract string RenderStatement(KeyedWriteParts parts);

    public IReadOnlyList<ModifyPlan> Compile(
        IEntity root,
        Func<IReadOnlyList<string>, Expression> keyQuery,
        IReadOnlyDictionary<string, object?> input)
    {
        if (!SqlDialect.SupportsUpdate)
            throw new NotSupportedException($"The selected SQL dialect does not support {Name}.");

        return OperationTarget.ResolveAll(MetaProvider, root, FieldPaths(input))
            .Select(target => CompileTarget(target, keyQuery, input))
            .ToArray();
    }

    private ModifyPlan CompileTarget(
        OperationTarget target,
        Func<IReadOnlyList<string>, Expression> keyQuery,
        IReadOnlyDictionary<string, object?> input)
    {
        var resolver = new QueryCompilationResolver(MetaProvider, functionProvider, SqlDialect, new CompilationState());
        var keyTable = (TableExpression)new QueryVisitor(resolver).Visit(keyQuery(target.KeyPaths));

        var keyAliases = keyTable.ProjectionItems.Select(item => item.Alias).ToArray();
        if (keyAliases.Length != target.KeyFields.Count)
            throw new InvalidOperationException($"{Name} could not resolve the key columns of '{target.Entity.Name}'.");

        var targetTable = SqlDialect.RenderTable((Entity)target.Entity);
        var keys = target.KeyFields
            .Select((keyField, index) => (
                TargetColumn: ColumnName(MetaProvider.GetField(target.Entity, keyField)),
                KeyAlias: keyAliases[index]))
            .ToArray();

        var targetInput = input
            .Where(pair => target.Fields.ContainsKey(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
        var assignments = BuildAssignments(resolver, target, targetInput);
        var generator = new SqlStatementGenerator(SqlDialect);
        var parts = generator.CreateKeyedWrite(
            keyTable,
            targetTable,
            keys,
            string.Join(", ", assignments.Select(assignment => $"{assignment.ColumnSql} = {assignment.ValueSql}")));

        return new ModifyPlan(
            target.Entity.Name,
            RenderStatement(parts),
            resolver.DbParameters.ToArray(),
            ConfirmationReasons(target, keyTable));
    }

    // Confirmation is structural, not based on a row count: a write without a Where can change
    // every row of its target, and a collection relation changes rows under each matched parent.
    private static IReadOnlyList<string> ConfirmationReasons(OperationTarget target, TableExpression keyTable)
    {
        var reasons = new List<string>();
        if (keyTable.SqlWhere.Count == 0)
            reasons.Add($"No Where clause: every row of '{target.Entity.Name}' will be updated.");
        if (target.IsCollection)
            reasons.Add($"'{target.RelationPath}' is a collection relation: each matched parent updates all of its related '{target.Entity.Name}' rows.");
        return reasons;
    }

    protected string QuoteColumn(Field field)
        => SqlDialect.QuoteIdentifier(ColumnName(field));

    private static string ColumnName(Field field)
        => field.DbColumn ?? field.Name;
}
