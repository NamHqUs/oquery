using System.Data;

#pragma warning disable IDE0130
namespace OQuery;
#pragma warning restore IDE0130
public interface ISqlDialect
{
    string Key
        => throw new NotSupportedException("A custom SQL dialect must provide a dialect identifier.");
    string? DefaultSchema => null;
    IEnumerable<SqlFunctionDefintion> CreateBuiltinFunctions() => [];
    string QuoteIdentifier(string identifier);
    string RenderCteIdentifier(string identifier)
        => QuoteIdentifier(identifier);
    string RenderTable(Entity entity);
    string RenderBoolean(bool value);
    string RenderStringLiteral(string value);
    string RenderStringConcatenation(string left, string right);
    string RenderArithmetic(string left, string @operator, string right)
        => $"{left} {@operator} {right}";
    string RenderTakePrefix(int count);
    string RenderPaging(int? skip, int? take);
    string RenderOrderField(
        string expression,
        string? field,
        string? alias,
        int ordinal)
        => alias is null ? expression : QuoteIdentifier(alias);
    string RenderGroupField(
        string expression,
        IReadOnlyList<string> fields,
        string? alias)
        => expression;
    string RenderOrder(string expression, bool descending)
        => $"{expression}{(descending ? " DESC" : " ASC")}";
    string FormatParameterValue(object? value);
    object? NormalizeParameterValue(object? value) => value;
    string PrepareCommandText(
        string commandText,
        IReadOnlyList<(string Name, object? Value)> parameters)
        => commandText;
    PreparedSqlCommand PrepareCommand(
        string commandText,
        IReadOnlyList<(string Name, object? Value)> parameters)
        => new(
            PrepareCommandText(commandText, parameters),
            parameters);
    void ValidateSqlStatement(string commandText) { }
    void ConfigureParameter(IDbDataParameter parameter, object? value)
    {
        parameter.Value = NormalizeParameterValue(value) ?? DBNull.Value;
    }

    void ConfigureCommand(IDbCommand command) { }
    string RenderCurrentDateTime() => "CURRENT_TIMESTAMP";
    bool SupportsRecursiveCte => false;
    bool SupportsUpdate => false;
    bool SupportsDelete => false;
    /// <summary>True when the dialect can return the generated keys of a multi-row insert (see RenderInsert).</summary>
    bool SupportsInsert => false;
    string RenderInsert(InsertParts parts)
        => $"INSERT INTO {parts.Target} ({parts.ColumnList})\nVALUES {parts.ValueList}";
    /// <summary>False when recursive CTEs cannot use UNION (SQL Server), so a data cycle cannot end.</summary>
    bool SupportsRecursiveUnion => false;
    /// <summary>False when the dialect rejects WITH in front of UPDATE; key CTEs are then inlined.</summary>
    bool SupportsCteBeforeWrite => true;
    string RenderDerivedTable(string subquery, string alias)
        => $"({subquery}) AS {alias}";
    string RenderKeyedUpdate(KeyedWriteParts parts)
        => $"{parts.CtePrefix}UPDATE {parts.Target}\nSET {parts.Assignments}\nWHERE EXISTS (SELECT 1 FROM {RenderDerivedTable(parts.KeySubquery, parts.KeyAlias)} WHERE {parts.KeyCondition})";
    bool RequiresRecursiveCteKeyword => SupportsRecursiveCte;
    RecursiveJoinRendering RenderRecursiveJoins(
        string source,
        IReadOnlyList<RecursiveJoin> joins)
        => new(
            source + string.Concat(joins.Select(join =>
                $"\n\t{join.JoinType} {join.Table} ON {string.Join(" AND ", join.Conditions)}")),
            []);
    string RenderRecursiveProjection(RecursiveProjectionContext context)
        => context.RenderedExpression;
    string RenderDateDifferenceInDays(string startDate, string endDate)
        => $"DATEDIFF(day, {startDate}, {endDate})";

    string RenderPaging(int? skip, int? take, bool hasOrderBy)
        => RenderPaging(skip, take);

    string RenderQueryWithParameters(
        string commandText,
        IReadOnlyList<(string Name, object? Value)> parameters)
        => parameters.Count == 0
            ? commandText
            : commandText + $"\n-- Parameters: {string.Join(", ", parameters.Select(parameter =>
                $"{parameter.Name} = {FormatParameterValue(parameter.Value)}"))}";
}

/// <summary>
/// The pieces of a multi-row insert. Columns and KeyColumns are quoted, and each row lists one rendered value per column.
/// </summary>
public sealed record InsertParts(
    string Target,
    IReadOnlyList<string> Columns,
    IReadOnlyList<IReadOnlyList<string>> Rows,
    IReadOnlyList<string> KeyColumns)
{
    public string ColumnList => string.Join(", ", Columns);
    public string ValueList => string.Join(", ", Rows.Select(row => $"({string.Join(", ", row)})"));
}

public sealed record PreparedSqlCommand(
    string CommandText,
    IReadOnlyList<(string Name, object? Value)> Parameters);

public sealed record RecursiveJoin(
    string JoinType,
    string Table,
    IReadOnlyList<string> Conditions);

public sealed record RecursiveJoinRendering(
    string FromClause,
    IReadOnlyList<string> AdditionalWhereConditions);

public sealed record RecursiveProjectionContext(
    Type ExpressionType,
    bool IsField,
    string RenderedExpression);
