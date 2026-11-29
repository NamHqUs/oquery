using Microsoft.Data.Sqlite;
namespace OQuery.UnitTest.Tests.Query.Execution;

[TestFixture]
public sealed class ExistenceProjectionExecutionTests
{
    [Test]
    public void AnyProjectionReturnsTrueOnlyForCustomersWithMatchingOrders()
    {
        var metadata = new MetadataProvider(
        [
            new Entity("Customers",
                [new Field("Id", "Id"), new Field("FirstName", "FirstName")],
                DbTable: "Users",
                Relations:
                [
                    new Relation("Orders", "Orders", RelationType.Collection, [new RelationItem("Id", "UserId")])
                ]),
            new Entity("Orders",
                [new Field("Id", "Id"), new Field("UserId", "UserId"), new Field("Status", "Status")],
                DbTable: "Orders")
        ]);

        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        Seed(connection);

        using var db = new OQueryEngine(connection, metadata, new SqliteDialect());

        var rows = db.QueryOqr("""
            Customers: Id, FirstName, Orders.Any(Status = <Open>) HasOpenOrders
            """).ToList();

        var hasOpenOrders = rows.ToDictionary(
            row => Convert.ToInt32(row["Id"]),
            row => Convert.ToBoolean(row["HasOpenOrders"]));

        Assert.That(hasOpenOrders, Is.EqualTo(new Dictionary<int, bool>
        {
            [1] = true,   // has one open and one closed order
            [2] = false,  // only closed orders
            [3] = false,  // no orders at all
            [4] = true,   // only an open order
        }));
        Assert.That(rows.Select(row => row["FirstName"]), Is.EqualTo(new[] { "Alice", "Bob", "Carol", "Dan" }));
    }

    private static void Seed(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE Users (Id INTEGER PRIMARY KEY, FirstName TEXT NOT NULL);
            CREATE TABLE Orders (Id INTEGER PRIMARY KEY, UserId INTEGER NOT NULL, Status TEXT NOT NULL);
            INSERT INTO Users (Id, FirstName) VALUES (1, 'Alice'), (2, 'Bob'), (3, 'Carol'), (4, 'Dan');
            INSERT INTO Orders (Id, UserId, Status) VALUES
                (10, 1, 'Open'),
                (11, 1, 'Closed'),
                (12, 2, 'Closed'),
                (13, 4, 'Open');
            """;
        command.ExecuteNonQuery();
    }
}
