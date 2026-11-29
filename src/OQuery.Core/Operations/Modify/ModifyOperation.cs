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

    public ModifyPlan Compile(
        IEntity root,
        Func<IReadOnlyList<string>, Expression> keyQuery,
        IReadOnlyDictionary<string, object?> input)
    {
        if (!SqlDialect.SupportsUpdate)
            throw new NotSupportedException($"The selected SQL dialect does not support {Name}.");

        var target = OperationTarget.Resolve(MetaProvider, root, FieldPaths(input));
        var resolver = new QueryCompilationResolver(MetaProvider, functionProvider, SqlDialect, new CompilationState());
        var keyTable = (TableExpression)new QueryVisitor(resolver).Visit(keyQuery(target.KeyPaths));

        if (keyTable.SqlWhere.Count == 0)
            throw new InvalidOperationException($"{Name} requires a Where clause to select the rows it changes.");

        var keyAliases = keyTable.ProjectionItems.Select(item => item.Alias).ToArray();
        if (keyAliases.Length != target.KeyFields.Count)
            throw new InvalidOperationException($"{Name} could not resolve the key columns of '{target.Entity.Name}'.");

        var targetTable = SqlDialect.RenderTable((Entity)target.Entity);
        var keys = target.KeyFields
            .Select((keyField, index) => (
                TargetColumn: ColumnName(MetaProvider.GetField(target.Entity, keyField)),
                KeyAlias: keyAliases[index]))
            .ToArray();

        var assignments = BuildAssignments(resolver, target, input);
        var generator = new SqlStatementGenerator(SqlDialect);
        var parts = generator.CreateKeyedWrite(
            keyTable,
            targetTable,
            keys,
            string.Join(", ", assignments.Select(assignment => $"{assignment.ColumnSql} = {assignment.ValueSql}")));

        return new ModifyPlan(
            generator.RenderKeyCount(keyTable),
            RenderStatement(parts),
            resolver.DbParameters.ToArray());
    }

    protected string QuoteColumn(Field field)
        => SqlDialect.QuoteIdentifier(ColumnName(field));

    private static string ColumnName(Field field)
        => field.DbColumn ?? field.Name;
}
