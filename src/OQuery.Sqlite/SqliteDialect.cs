#pragma warning disable IDE0130
namespace OQuery;
#pragma warning restore IDE0130

public sealed class SqliteDialect(string? schema = null) : SqlDialectBase
{
    public override string Key => "Sqlite";
    public override string? DefaultSchema => schema;
    public override bool SupportsRecursiveCte => true;
    public override bool SupportsUpdate => true;
    public override bool SupportsInsert => true;
    public override string RenderInsert(InsertParts parts)
        => $"{base.RenderInsert(parts)}\nRETURNING {string.Join(", ", parts.KeyColumns)}";
    public override IEnumerable<SqlFunctionDefintion> CreateBuiltinFunctions()
        => new SqliteFunctionDefinitionBuiltin().CreateAllFunctions();

    protected override IReadOnlyList<string> ForbiddenKeywords =>
    [
        "ALTER", "ANALYZE", "ATTACH", "CREATE", "DELETE", "DETACH", "DROP",
        "INSERT", "INTO", "PRAGMA", "REINDEX", "REPLACE", "TRUNCATE", "UPDATE",
        "VACUUM"
    ];
    protected override bool SupportsBracketIdentifiers => true;
    protected override bool SupportsBacktickIdentifiers => true;

    public override string QuoteIdentifier(string identifier)
        => $"\"{identifier.Replace("\"", "\"\"")}\"";

    public override string RenderTable(Entity entity)
        => entity.IsRawSql
            ? ValidateRawSqlEntity(entity.DbTable)
            : string.IsNullOrWhiteSpace(ResolveSchema(entity.DbSchema))
                || string.Equals(ResolveSchema(entity.DbSchema), "dbo", StringComparison.OrdinalIgnoreCase)
                ? QuoteIdentifier(entity.DbTable ?? entity.Name)
                : $"{QuoteIdentifier(ResolveSchema(entity.DbSchema)!)}.{QuoteIdentifier(entity.DbTable ?? entity.Name)}";

    public override string RenderBoolean(bool value) => value ? "1" : "0";
    public override string RenderStringLiteral(string value) => $"'{value.Replace("'", "''")}'";

    public override string RenderStringConcatenation(string left, string right) => $"{left} || {right}";

    // SQLite divides integers as integers when NUMERIC columns hold whole values; Number division must stay decimal.
    public override string RenderArithmetic(string left, string @operator, string right)
        => @operator == "/"
            ? $"CAST({left} AS REAL) / {right}"
            : base.RenderArithmetic(left, @operator, right);

    public override string RenderTakePrefix(int count) => string.Empty;
    public override string RenderCurrentDateTime() => "datetime('now', 'localtime')";
    public override string RenderDateDifferenceInDays(string startDate, string endDate)
        => $"CAST(julianday(date({endDate})) - julianday(date({startDate})) AS INTEGER)";

    public override string RenderPaging(int? skip, int? take)
    {
        if (take is null && skip is null)
            return string.Empty;

        return $" LIMIT {(take?.ToString() ?? "-1")}" +
            (skip is null ? string.Empty : $" OFFSET {skip}");
    }
}
