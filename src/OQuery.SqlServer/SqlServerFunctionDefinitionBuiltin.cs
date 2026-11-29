#pragma warning disable IDE0130
namespace OQuery;
#pragma warning restore IDE0130

internal sealed class SqlServerFunctionDefinitionBuiltin : BuiltinSqlFunctions
{
    protected override string Dialect => "SqlServer";

    protected override string CurrentDateTimeSql => "GETDATE()";

    public override IEnumerable<SqlFunctionDefintion> CreateAllFunctions() =>
        base.CreateAllFunctions().Append(GetDate()).Append(Round());

    private SqlFunctionDefintion GetDate() =>
        Create("GetDate", [], DataType.Datetime, "Returns the current date and time.", "GETDATE()");

    // SQL Server's AVG over an INT column returns an INT, so the argument is cast to FLOAT to match the other engines.
    protected override SqlFunctionDefintion Average() =>
        Create("Avg", [new("expression", DataType.Number)], DataType.Number,
            "Returns the average of numeric values.", "AVG(CAST({1} AS FLOAT))");

    protected override SqlFunctionDefintion AverageIf() =>
        Create("AvgIf",
            [new("expression", DataType.Number), new("predicate", DataType.Boolean)],
            DataType.Number, "Averages related values matching a predicate.",
            "AVG(CASE WHEN {2} THEN CAST({1} AS FLOAT) END)");

    private SqlFunctionDefintion Round() =>
        Create("Round", [new("value", DataType.Number), new("digits", DataType.Number)], 
            DataType.Number, "Rounds a number to the specified number of decimal places.",
            "ROUND({1}, {2})");
}
