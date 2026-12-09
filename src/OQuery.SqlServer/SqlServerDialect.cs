#pragma warning disable IDE0130
namespace OQuery;
#pragma warning restore IDE0130

public sealed class SqlServerDialect(string schema = "dbo") : SqlDialectBase
{
    public override string Key => "SqlServer";
    public override string? DefaultSchema => schema;
    public override bool SupportsRecursiveCte => true;
    public override bool SupportsUpdate => true;
    public override bool SupportsInsert => true;
    public override string RenderInsert(InsertParts parts)
    {
        var insert = $"INSERT INTO {parts.Target} ({parts.ColumnList})\nOUTPUT {string.Join(", ", parts.KeyColumns.Select(column => $"INSERTED.{column}"))}\nVALUES {parts.ValueList}";

        // The database decides whether an explicit identity value is needed: IDENTITY_INSERT is switched on only when the
        // table has an identity column among the inserted columns. Other values are validated by the database as usual.
        // IDENTITY_INSERT is scoped to the session, so the CATCH branch switches it off before rethrowing.
        var tableLiteral = $"N'{parts.Target.Replace("'", "''")}'";
        var columnLiterals = string.Join(", ", parts.Columns.Select(column => $"N'{column.Replace("'", "''")}'"));
        return $"DECLARE @OQueryIdentityInsert bit = CASE WHEN EXISTS (SELECT 1 FROM sys.identity_columns AS ic " +
            $"WHERE ic.object_id = OBJECT_ID({tableLiteral}) AND QUOTENAME(ic.name) IN ({columnLiterals})) THEN 1 ELSE 0 END;\n" +
            $"IF @OQueryIdentityInsert = 1 SET IDENTITY_INSERT {parts.Target} ON;\n" +
            $"BEGIN TRY\n{insert};\nEND TRY\n" +
            $"BEGIN CATCH\n\tIF @OQueryIdentityInsert = 1 SET IDENTITY_INSERT {parts.Target} OFF;\n\tTHROW;\nEND CATCH\n" +
            $"IF @OQueryIdentityInsert = 1 SET IDENTITY_INSERT {parts.Target} OFF;";
    }
    public override bool RequiresRecursiveCteKeyword => false;
    public override bool SupportsRecursiveUnion => false;
    public override string RenderRecursiveProjection(RecursiveProjectionContext context)
        => !context.IsField && context.ExpressionType == typeof(decimal)
            ? $"CAST({context.RenderedExpression} AS decimal(38, 18))"
            : context.RenderedExpression;
    public override IEnumerable<SqlFunctionDefintion> CreateBuiltinFunctions()
        => new SqlServerFunctionDefinitionBuiltin().CreateAllFunctions();

    protected override IReadOnlyList<string> ForbiddenKeywords =>
    [
        "ALTER", "BACKUP", "BULK", "CREATE", "DBCC", "DELETE", "DENY", "DROP",
        "EXEC", "EXECUTE", "GRANT", "INSERT", "INTO", "MERGE", "RESTORE",
        "REVOKE", "TRUNCATE", "UPDATE"
    ];
    protected override bool SupportsBracketIdentifiers => true;
    protected override bool SupportsNestedBlockComments => true;
    protected override bool DoublesBracketIdentifierClosingEscape => true;

    public override string QuoteIdentifier(string identifier)
        => $"[{identifier.Replace("]", "]]")}]";

    public override string RenderTable(Entity entity)
        => entity.IsRawSql
            ? ValidateRawSqlEntity(entity.DbTable)
            : $"{QuoteIdentifier(ResolveSchema(entity.DbSchema)!)}.{QuoteIdentifier(entity.DbTable ?? entity.Name)}";

    public override string RenderBoolean(bool value) => value ? "1" : "0";
    public override string RenderStringLiteral(string value) => $"N'{value.Replace("'", "''")}'";

    public override string RenderStringConcatenation(string left, string right) => $"{left} + {right}";

    public override string RenderTakePrefix(int count) => $"TOP {count} ";
    public override string RenderCurrentDateTime() => "GETDATE()";

    public override string RenderPaging(int? skip, int? take)
        => skip is null
            ? string.Empty
            : $" OFFSET {skip} ROWS" +
              (take is null ? string.Empty : $" FETCH NEXT {take} ROWS ONLY");

    public override string RenderPaging(int? skip, int? take, bool hasOrderBy)
        => skip is null
            ? RenderPaging(skip, take)
            : (hasOrderBy ? string.Empty : " ORDER BY (SELECT 1)") +
              $" OFFSET {skip} ROWS" +
              (take is null ? string.Empty : $" FETCH NEXT {take} ROWS ONLY");

    public override string RenderQueryWithParameters(
        string commandText,
        IReadOnlyList<(string Name, object? Value)> parameters)
    {
        if (parameters.Count == 0)
            return commandText;

        var declarations = parameters
            .Select(parameter =>
                $"{parameter.Name} {GetSqlServerType(parameter.Value)} = {FormatParameterValue(parameter.Value)}")
            .ToArray();
        var declarationText = declarations.Length == 1
            ? "DECLARE " + declarations[0] + ";"
            : "DECLARE " + declarations[0] + ",\n\t" +
                string.Join(",\n\t", declarations.Skip(1)) + ";";

        return declarationText + "\n" + commandText;
    }

    private static string GetSqlServerType(object? value)
        => value switch
        {
            null => "nvarchar(4000)",
            string => "nvarchar(4000)",
            bool => "bit",
            byte or short or int or long => "int",
            float or double => "float",
            decimal => "decimal(38, 18)",
            DateTime or DateTimeOffset => "datetime2",
            Guid => "uniqueidentifier",
            _ => "nvarchar(4000)"
        };
}
