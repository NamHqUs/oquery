using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using OQuery.UnitTest.Setup;

namespace OQuery.UnitTest.Tests.Query.Execution;

[TestFixture]
internal sealed class BuiltinFunctionExamplesTests
{
    private const string ReferenceDialect = "Sqlite";
    private const string SalesDomain = "Sales_Domain.json";

    private static readonly Regex IsoDate = new(@"^\d{4}-\d{2}-\d{2}", RegexOptions.Compiled);
    private static readonly Regex UsDate = new(@"^\d{2}/\d{2}/\d{4}$", RegexOptions.Compiled);

    private static readonly IReadOnlyList<DbTarget> Dialects = DbTypeRegistry.EnabledTargets().ToList();

    private const string NorthStarDataset = "northstar-demo";

    // One example per built-in function, copied verbatim from builtin-function-catalog.json so each one
    // runs as-is on the Sales demo domain.
    private static readonly IReadOnlyList<BuiltinExample> Examples =
    [
        new("Count", "Customers: City, Count() CustomerCount, Count(LastName) NamedCustomerCount"),
        new("Sum", "OrderItems: ProductId, Sum(Quantity * UnitPrice) Revenue"),
        new("Avg", "OrderItems: ProductId, Avg(UnitPrice) AveragePrice"),
        new("Max", "OrderItems: ProductId, Max(UnitPrice) HighestPrice"),
        new("Min", "OrderItems: ProductId, Min(UnitPrice) LowestPrice"),
        new("CountIf", "Orders: Channel, CountIf(Status = <Open>) OpenOrders"),
        new("SumIf", "OrderItems: ProductId, SumIf(Quantity, DiscountAmount > <0>) DiscountedQuantity"),
        new("AvgIf", "OrderItems: ProductId, AvgIf(UnitPrice, Quantity >= <5>) BulkUnitPrice"),
        new("MinIf", "OrderItems: ProductId, MinIf(UnitPrice, Quantity >= <5>) LowestBulkPrice"),
        new("MaxIf", "OrderItems: ProductId, MaxIf(UnitPrice, DiscountAmount > <0>) HighestDiscountedPrice"),
        new("Where.Count", "Orders: Channel, Where(Status = <Open>).Count() OpenOrders"),
        new("Where.Sum", "OrderItems: ProductId, Where(DiscountAmount > <0>).Sum(Quantity) DiscountedQuantity"),
        new("Where.Avg", "OrderItems: ProductId, Where(Quantity >= <5>).Avg(UnitPrice) BulkUnitPrice"),
        new("Where.Min", "OrderItems: ProductId, Where(Quantity >= <5>).Min(UnitPrice) LowestBulkPrice"),
        new("Where.Max", "OrderItems: ProductId, Where(DiscountAmount > <0>).Max(UnitPrice) HighestDiscountedPrice"),
        new("MedicalLossRatio", "Products: Category, MedicalLossRatio(CostPrice, UnitPrice) LossRatioPercent"),
        new("CountOver", "Sellers: Id, DepartmentId, CountOver(Id, DepartmentId) DepartmentHeadcount"),
        new("SumOver", "Sellers: Id, DepartmentId, Salary, SumOver(Salary, DepartmentId) DepartmentPayroll"),
        new("AverageOver", "Sellers: Id, DepartmentId, Salary, AverageOver(Salary, DepartmentId) DepartmentAverageSalary"),
        new("MaxOver", "Sellers: Id, DepartmentId, Salary, MaxOver(Salary, DepartmentId) DepartmentMaximumSalary"),
        new("MinOver", "Sellers: Id, DepartmentId, Salary, MinOver(Salary, DepartmentId) DepartmentMinimumSalary"),
        new("Lag", "OrderItems: Id, UnitPrice, Lag(UnitPrice, <1>, Id) PreviousUnitPrice"),
        new("WindowSum", "OrderItems: Id, Quantity, WindowSum(Quantity, Id) RunningQuantity"),
        new("Rank", "Products: Id, Category, UnitPrice, Rank(Category, UnitPrice) PriceRankInCategory"),
        new("RowNumber", "Orders: Id, UserId, OrderDate, RowNumber(UserId, OrderDate) OrderSequenceNewestFirst", TieColumns: ["UserId", "OrderDate"]),
        new("NullIf", "Products: Id, CostPrice / NullIf(UnitPrice, <0>) CostRatio"),
        new("IfNull", "Sellers: Id, FirstName, IfNull(Salary, <0>) SalaryOrZero"),
        new("Concat", "Sellers: Id, Concat(LastName, <,>, FirstName) FullName"),
        new("MonthKey", "Orders: OrderDate.MonthKey() OrderMonth, Count() OrderCount"),
        new("Day", "Sellers: Id, HireDate.Day() HireDay"),
        new("Month", "Sellers: Id, HireDate.Month() HireMonth"),
        new("Year", "Sellers: Id, HireDate.Year() HireYear"),
        new("DateAdd", "Orders: Id, OrderDate.DateAdd(<30>) DueDate"),
        new("MonthAdd", "Orders: Id, OrderDate.MonthAdd(<12>) RenewalDate"),
        new("YearAdd", "Orders: Id, OrderDate.YearAdd(<2>) ExpiryDate"),
        new("YearsTo", "Sellers: Id, HireDate.YearsTo(<2025-10-31>) CompletedYears"),
        new("MonthsTo", "Sellers: Id, HireDate.MonthsTo(<2025-10-31>) CompletedMonths"),
        new("DaysTo", "Sellers: Id, HireDate.DaysTo(<2025-10-31>) CompletedDays"),
        new("YearsToNow", "Sellers: Id, HireDate.YearsToNow() TenureYears"),
        new("MonthsToNow", "Sellers: Id, HireDate.MonthsToNow() TenureMonths"),
        new("DaysToNow", "Orders: Id, OrderDate.DaysToNow() DaysOld"),
        new("Any", "Customers: Id, FirstName, Orders.Any(Status = <Open>) HasOpenOrders"),
        new("NotAny", "Customers: Id, FirstName, Orders.NotAny() HasNoOrders"),
    ];

    private readonly Dictionary<string, Lazy<OQueryEngine>> _engines = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Lazy<Snapshot>> _references = new(StringComparer.OrdinalIgnoreCase);

    [OneTimeSetUp]
    public void SetUp()
    {
        var entities = LoadMetadata();

        foreach (var dialect in Dialects)
            _engines[dialect.Name] = new Lazy<OQueryEngine>(() => CreateEngine(dialect, entities));

        foreach (var example in Examples)
            _references[example.Function] = new Lazy<Snapshot>(() => Run(ReferenceDialect, example));
    }

    [OneTimeTearDown]
    public void TearDown()
    {
        foreach (var engine in _engines.Values.Where(engine => engine.IsValueCreated))
            engine.Value.Dispose();
    }

    public static IEnumerable<TestCaseData> ExampleCases()
        => from dialect in Dialects
           from example in Examples
           select new TestCaseData(dialect.Name, example.Function)
               .SetName($"{dialect.Name} / {example.Function}");

    [TestCaseSource(nameof(ExampleCases))]
    public void ExampleMatchesReferenceValues(string dialect, string function)
    {
        var example = Examples.Single(candidate => string.Equals(candidate.Function, function, StringComparison.OrdinalIgnoreCase));
        var expected = _references[function].Value;

        var actual = Run(dialect, example, expected.Columns);

        var (expectedRows, actualRows) = example.TieColumns is null
            ? (expected.Rows, actual.Rows)
            : ExcludeTiedRows(expected, actual, example.TieColumns);

        Assert.That(actualRows, Is.EqualTo(expectedRows), $"{dialect}: {function} differs from {ReferenceDialect}\n{Diff(expectedRows, actualRows)}");
    }

    private static (IReadOnlyList<string> Expected, IReadOnlyList<string> Actual) ExcludeTiedRows(
        Snapshot expected,
        Snapshot actual,
        IReadOnlyList<string> tieColumns)
    {
        var indexes = tieColumns
            .Select(column => expected.Columns.ToList().FindIndex(candidate => string.Equals(candidate, column, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        if (indexes.Any(index => index < 0))
            Assert.Fail($"Tie columns [{string.Join(", ", tieColumns)}] are not all in the result columns.");

        string KeyOf(string row) => string.Join("|", row.Split('|').Where((_, index) => indexes.Contains(index)));

        var tiedKeys = expected.Rows
            .GroupBy(KeyOf)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);

        return (
            expected.Rows.Where(row => !tiedKeys.Contains(KeyOf(row))).ToList(),
            actual.Rows.Where(row => !tiedKeys.Contains(KeyOf(row))).ToList());
    }

    private static string Diff(IReadOnlyList<string> expected, IReadOnlyList<string> actual)
    {
        var mismatches = Enumerable.Range(0, Math.Max(expected.Count, actual.Count))
            .Where(index => index >= expected.Count || index >= actual.Count || expected[index] != actual[index])
            .Take(3)
            .Select(index => $"  row {index}: expected [{(index < expected.Count ? expected[index] : "-")}] actual [{(index < actual.Count ? actual[index] : "-")}]");
        return $"rows: expected {expected.Count}, actual {actual.Count}\n{string.Join("\n", mismatches)}";
    }

    private Snapshot Run(string dialect, BuiltinExample example, IReadOnlyList<string>? columns = null)
    {
        var query = _engines[dialect].Value.QueryOqr(example.OQuery);
        List<Dictionary<string, object?>> rows;
        try
        {
            rows = query.ToList();
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                $"{dialect}: {example.Function} failed. Generated SQL:\n{query.ToSql().CommandText}", exception);
        }
        if (rows.Count == 0)
            return new Snapshot([], []);

        // Compare by the reference's column names so every dialect is checked on the same values in the same order.
        var selected = columns ?? rows[0].Keys.ToList();
        var formatted = rows.Select(row => string.Join("|", selected.Select(column => FormatValue(FindValue(row, column, dialect, example.Function))))).Order(StringComparer.Ordinal).ToList();
        return new Snapshot(selected, formatted);
    }

    private static object? FindValue(Dictionary<string, object?> row, string column, string dialect, string function)
    {
        var key = row.Keys.FirstOrDefault(candidate => string.Equals(candidate, column, StringComparison.OrdinalIgnoreCase));
        if (key is null)
            Assert.Fail($"{dialect}: {function} result has no column [{column}].");
        return row[key!];
    }

    private static string FormatValue(object? value)
    {
        switch (value)
        {
            case null or DBNull:
                return "NULL";
            case bool flag:
                return flag ? "1" : "0";
            case DateTime date:
                return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            case DateOnly date:
                return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        // Providers return numbers and dates in their own types or as text, so compare their invariant text.
        var text = (Convert.ToString(value, CultureInfo.InvariantCulture) ?? "NULL").Trim();
        if (IsoDate.IsMatch(text))
            return text[..10];
        if (UsDate.IsMatch(text))
            return DateTime.ParseExact(text, "MM/dd/yyyy", CultureInfo.InvariantCulture).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            return Math.Round(number, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.InvariantCulture);
        return text;
    }

    private static OQueryEngine CreateEngine(DbTarget target, IEnumerable<OQuery.Entity> metadata)
    {
        var dialect = target.CreateDialect();
        // Flat-layout scripts create tables without a schema prefix, so drop the domain's schema for them.
        var entities = target.UsesSchemas
            ? metadata
            : metadata.Select(entity => entity with { DbSchema = null });
        return new OQueryEngine(
            target.Open(NorthStarDataset),
            new MetadataProvider(entities),
            new FunctionProvider(dialect),
            dialect);
    }

    private static List<OQuery.Entity> LoadMetadata()
    {
        var domains = NorthStarDomainTests.GetDomainsRoot();
        return NorthStarDomainTests.LoadDomain(Path.Combine(domains, SalesDomain)).ToList();
    }

    private sealed record Snapshot(IReadOnlyList<string> Columns, IReadOnlyList<string> Rows);

    // TieColumns: rows sharing these values have an arbitrary order in SQL, so their ranks are not comparable.
    private sealed record BuiltinExample(string Function, string OQuery, IReadOnlyList<string>? TieColumns = null);
}
