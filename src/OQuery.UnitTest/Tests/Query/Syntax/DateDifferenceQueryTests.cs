using Microsoft.Data.Sqlite;
using OQuery.QueryDefinitions.Parsers;
using OQuery.UnitTest.Setup;

namespace OQuery.UnitTest.Tests.Query.Syntax;

public sealed class DateDifferenceQueryTests : QueryTestBase
{
    public DateDifferenceQueryTests(DbTarget target) : base(target) { }

    // Seed (unit-test): StaffMembers has six rows; Frank (6) is his own manager, Charlie and Evan were hired before their managers.
    protected override IEnumerable<Entity> LoadEntities() =>
    [
        new Entity("StaffMembers",
            [new Field("Id", "Id"), new Field("FirstName", "FirstName"), new Field("ManagerId", "ManagerId"), new Field("HireDate", "HireDate", DataType.Datetime)],
            DbSchema: "dbo",
            DbTable: "StaffMembers")
    ];

    private static readonly Entity[] Metadata =
    [
        new(
            Name: "Customers",
            Fields:
            [
                new Field("Id", "Id"),
                new Field("Name", "Name")
            ]),
        new(
            Name: "Invoices",
            Fields:
            [
                new Field("Id", "Id"),
                new Field("CustomerId", "CustomerId"),
                new Field("InvoiceNumber", "InvoiceNumber"),
                new Field("InvoiceDate", "InvoiceDate"),
                new Field("DueDate", "DueDate")
            ],
            Relations:
            [
                new(
                    Name: "Customer",
                    RefEntity: "Customers",
                    Type: RelationType.Lookup,
                    RefKeys: [new("CustomerId", "Id")])
            ])
    ];

    private static QueryStatement CreateQuery()
        => new("Invoices")
        {
            Projections =
            [
                new(new FieldDefinition("InvoiceNumber")),
                new(new FieldDefinition("Customer.Name")),
                new(new FieldDefinition("InvoiceDate")),
                new(
                    new FunctionFieldDefinition("DaysTo",
                    [
                        new FieldDefinition("DueDate"),
                        new FunctionFieldDefinition("GETDATE", [])
                    ]),
                    "DaysOverdue")
            ],
            Take = 50
        };

    [Test]
    public async Task DateDifferenceProjectionExecutesOnSqlite()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE "Customers" (
                    "Id" INTEGER PRIMARY KEY,
                    "Name" TEXT NOT NULL
                );
                CREATE TABLE "Invoices" (
                    "Id" INTEGER PRIMARY KEY,
                    "CustomerId" INTEGER NOT NULL,
                    "InvoiceNumber" TEXT NOT NULL,
                    "InvoiceDate" TEXT NOT NULL,
                    "DueDate" TEXT NOT NULL
                );
                INSERT INTO "Customers" ("Id", "Name")
                VALUES (1, 'Ada');
                INSERT INTO "Invoices"
                    ("Id", "CustomerId", "InvoiceNumber", "InvoiceDate", "DueDate")
                VALUES
                    (1, 1, 'INV-001', date('now', 'localtime'), date('now', 'localtime', '-3 days'));
                """;
            command.ExecuteNonQuery();
        }

        using var context = new OQueryEngine(
            connection,
            new MetadataProvider(Metadata),
            new FunctionProvider(new SqliteDialect()), new SqliteDialect());
        var queryResult = await context.Query(CreateQuery()).ToListWithTotalRecordsAsync();
        var record = queryResult.Records.Single();

        Assert.That(queryResult.TotalRecords, Is.EqualTo(1));
        Assert.That(record["InvoiceNumber"], Is.EqualTo("INV-001"));
        Assert.That(record["Customer.Name"], Is.EqualTo("Ada"));
        Assert.That(Convert.ToInt32(record["DaysOverdue"]), Is.EqualTo(3));
    }

    [Test]
    public void FieldReceiverFunctionRejectsFirstArgumentTypeMismatch()
    {
        var query = new QueryStatement("StaffMembers")
        {
            Projections = [new(new FunctionFieldDefinition("FirstName.DaysTo", [new FieldDefinition("HireDate")]), "Days")]
        };

        Assert.That(() => _db.Query(query).ToSql(),
            Throws.InstanceOf<FormatException>().With.Message.Contains("FirstName"));
    }

    [Test]
    public void ToNowAndDateRangeFunctionsCountCompletedUnits()
    {
        var definition = QueryDefinitionOQueryParser.Parse("""
            StaffMembers: Id, HireDate.YearsToNow() Years, HireDate.DaysToNow() Days, HireDate.YearsTo(<2026-01-01>) YearsBetween
            """);
        var hireDates = _db.Query("StaffMembers").Select("Id", "HireDate").ToList()
            .ToDictionary(
                employee => Convert.ToInt64(employee["Id"]),
                employee => Convert.ToDateTime(employee["HireDate"]));
        var today = DateTime.Today;

        var rows = _db.Query(definition).ToList();

        Assert.That(rows, Has.Count.EqualTo(hireDates.Count));
        foreach (var row in rows)
        {
            var hired = hireDates[Convert.ToInt64(row["Id"])];
            Assert.Multiple(() =>
            {
                Assert.That(Convert.ToInt64(row["Years"]), Is.EqualTo(CompletedYears(hired, today)));
                Assert.That(Convert.ToInt64(row["Days"]), Is.EqualTo((today - hired).Days));
                Assert.That(Convert.ToInt64(row["YearsBetween"]), Is.EqualTo(CompletedYears(hired, new DateTime(2026, 1, 1))));
            });
        }
    }

    [Test]
    public void EntityJoinToSameEntityFiltersMembersHiredBeforeManager()
    {
        var definition = QueryDefinitionOQueryParser.Parse("""
            StaffMembers:
              Join StaffMembers m On Id = m.ManagerId
              Select FirstName ManagerName, HireDate ManagerHireDate,
                m.FirstName MemberName, m.HireDate MemberHireDate
              Where m.HireDate < HireDate
            """);
        var employees = _db.Query("StaffMembers").Select("Id", "FirstName", "ManagerId", "HireDate").ToList();
        var byId = employees.ToDictionary(employee => Convert.ToInt64(employee["Id"]));
        var expected = employees
            .Where(member => member["ManagerId"] is not (null or DBNull))
            .Select(member => (Member: member, Manager: byId[Convert.ToInt64(member["ManagerId"])]))
            .Where(pair => Convert.ToDateTime(pair.Member["HireDate"]) < Convert.ToDateTime(pair.Manager["HireDate"]))
            .Select(pair => $"{pair.Manager["FirstName"]}|{pair.Member["FirstName"]}")
            .Order()
            .ToArray();

        var rows = _db.Query(definition).ToList()
            .Select(row => $"{row["ManagerName"]}|{row["MemberName"]}")
            .Order()
            .ToArray();

        Assert.That(rows, Is.EqualTo(expected));
    }

    private static long CompletedYears(DateTime from, DateTime to)
    {
        var years = to.Year - from.Year;
        return from.AddYears(years) > to ? years - 1 : years;
    }
}
