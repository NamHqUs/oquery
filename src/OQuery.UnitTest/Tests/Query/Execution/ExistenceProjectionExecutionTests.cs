namespace OQuery.UnitTest.Tests.Query.Execution;

// Seed (unit-test): Customers and Orders.
public sealed class ExistenceProjectionExecutionTests : QueryTestBase
{
    public ExistenceProjectionExecutionTests(DbTarget target) : base(target) { }

    protected override IEnumerable<Entity> LoadEntities() =>
    [
        new Entity("Customers",
            [new Field("Id", "Id"), new Field("FirstName", "FirstName")],
            DbSchema: "dbo",
            DbTable: "Customers",
            Relations:
            [
                new Relation("Orders", "Orders", RelationType.Collection, [new RelationItem("Id", "UserId")])
            ]),
        new Entity("Orders",
            [new Field("Id", "Id"), new Field("UserId", "UserId"), new Field("Status", "Status")],
            DbSchema: "dbo",
            DbTable: "Orders")
    ];

    [Test]
    public void AnyProjectionReturnsTrueOnlyForCustomersWithMatchingOrders()
    {
        var rows = _db.QueryOqr("""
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
        Assert.That(rows.OrderBy(row => Convert.ToInt32(row["Id"])).Select(row => row["FirstName"]),
            Is.EqualTo(new[] { "Alice", "Bob", "Carol", "Dan" }));
    }
}
