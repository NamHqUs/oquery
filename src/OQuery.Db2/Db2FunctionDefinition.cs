#pragma warning disable IDE0130
using static OQuery.SqlFunctionDefintion;

namespace OQuery;
#pragma warning restore IDE0130

internal sealed class Db2FunctionDefinition : BuiltinSqlFunctions
{
    protected override string Dialect => "Db2";

    protected override string CurrentDateTimeSql => "CURRENT TIMESTAMP";

    public override IEnumerable<SqlFunctionDefintion> CreateAllFunctions() =>
        base.CreateAllFunctions().Append(Round());

    protected override SqlFunctionDefintion MedicalLossRatio() =>
        Create("MedicalLossRatio",
            [new("claimsPaid", DataType.Number), new("premiumRevenue", DataType.Number)],
            DataType.Number, "Calculates paid claims as a percentage of premium revenue.",
            "ROUND(CAST(100.0 AS DECIMAL(31, 15)) * COALESCE(MAX({1}), 0) " +
            "/ NULLIF(MAX({2}), 0), 2)");

    // DB2 rejects an untyped parameter as the counted value (SQL0418N); casting it keeps the count unchanged.
    protected override SqlFunctionDefintion CountIf() =>
        Create("CountIf",
            [new("expression", DataType.Number, 1), new("predicate", DataType.Boolean)],
            DataType.Number,
            "Counts related rows matching a predicate, or non-null expression values on matching rows.",
            "COUNT(CASE WHEN {2} THEN CAST({1} AS INTEGER) END)", bindArgumentsFromEnd: true);

    private SqlFunctionDefintion DatePart(string name, string function) =>
        Create(name, [new("extractDate", DataType.Datetime)], DataType.Number,
            $"Extracts the {name.ToLowerInvariant()} part from a date.",
            $"{function}(CAST({{1}} AS DATE))");

    private SqlFunctionDefintion Round() =>
        Create("Round", [new("value", DataType.Number), new("digits", DataType.Number)],
            DataType.Number, "Rounds a number to the specified number of decimal places.",
            "ROUND({1}, {2})");

    protected override SqlFunctionDefintion Concat() =>
        Create("Concat",
            [new("first", DataType.String), new("separator", DataType.String), new("last", DataType.String)],
            DataType.String, "Concatenates three text values.", "({1} || {2} || {3})");

    protected override SqlFunctionDefintion DateSub() => DateDifference(
        "DATESUB", "DAYS(CAST({2} AS DATE)) - DAYS(CAST({1} AS DATE))",
        "Returns the number of elapsed whole days from startDate to endDate.");

    protected override SqlFunctionDefintion Day() => DatePart("Day", "DAY");
    protected override SqlFunctionDefintion Month() => DatePart("Month", "MONTH");
    protected override SqlFunctionDefintion Year() => DatePart("Year", "YEAR");

    protected override SqlFunctionDefintion MonthSub() => DateDifference(
        "MONTHSUB", "((YEAR(CAST({2} AS DATE)) - YEAR(CAST({1} AS DATE))) * 12 + MONTH(CAST({2} AS DATE)) - MONTH(CAST({1} AS DATE)))",
        "Returns the number of calendar-month boundaries from startDate to endDate.");

    protected override SqlFunctionDefintion YearSub() => DateDifference(
        "YEARSUB", "(YEAR(CAST({2} AS DATE)) - YEAR(CAST({1} AS DATE)))",
        "Returns the number of calendar-year boundaries from startDate to endDate.");

    protected override SqlFunctionDefintion DateAdd() => DateAdjustment(
        "DATEADD", "{1} + {2} DAYS",
        "Adds the specified number of days to a date or date-time.");

    protected override SqlFunctionDefintion MonthAdd() => DateAdjustment(
        "MONTHADD", "{1} + {2} MONTHS",
        "Adds the specified number of months to a date or date-time.");

    protected override SqlFunctionDefintion YearAdd() => DateAdjustment(
        "YEARADD", "{1} + {2} YEARS",
        "Adds the specified number of years to a date or date-time.");

    protected override SqlFunctionDefintion MonthKey() =>
        Create("MonthKey", [new("value", DataType.Datetime)], DataType.String,
            "Formats a date as a year-month key.", "VARCHAR_FORMAT({1}, 'YYYY-MM')");

    protected override SqlFunctionDefintion YearsTo() =>
        Create("YearsTo",
            [new("startDate", DataType.Datetime), new("endDate", DataType.Datetime)],
            DataType.Number, "Returns completed years between a birth date and an as-of date.",
            "(YEAR(CAST({2} AS DATE)) - YEAR(CAST({1} AS DATE)) - " +
            "CASE WHEN MONTH(CAST({2} AS DATE)) * 100 + DAY(CAST({2} AS DATE)) < " +
            "MONTH(CAST({1} AS DATE)) * 100 + DAY(CAST({1} AS DATE)) THEN 1 ELSE 0 END)");

    protected override SqlFunctionDefintion ElapsedYears() =>
        Create("ElapsedYears",
            [new("startDate", DataType.Datetime), new("endDate", DataType.Datetime)],
            DataType.Number, "Returns fractional years elapsed between two dates.",
            "(DECIMAL(DAYS(CAST({2} AS DATE)) - DAYS(CAST({1} AS DATE)), 18, 6) / 365.2425)");

    protected override SqlFunctionDefintion Lag() =>
        Create("Lag",
            [new("expression", DataType.Number), new("offset", DataType.Number), new("orderBy", DataType.String)],
            DataType.Number, "Returns the previous row's value in ascending order.",
            "LAG({1}, 1) OVER (ORDER BY {3} ASC)");

    private SqlFunctionDefintion DateDifference(string name, string template, string description) =>
        Create(name, [new("startDate", DataType.Datetime), new("endDate", DataType.Datetime)],
            DataType.Number, description, template);

    private SqlFunctionDefintion DateAdjustment(string name, string template, string description) =>
        Create(name, [new("value", DataType.Datetime), new("amount", DataType.Number)],
            DataType.Datetime, description, template);
}
