namespace OQuery.UnitTest.Tests.Query.Execution;

// Seed (unit-test): Products and OrderItems. Product 1 has 3 items, product 2 has 2, product 3 has 1, product 4 has 4.
public sealed class MultipleWhereExecutionTests : QueryTestBase
{
    public MultipleWhereExecutionTests(DbTarget target) : base(target) { }

    protected override IEnumerable<Entity> LoadEntities() =>
    [
        new Entity("Products",
            [new Field("Id", "Id"), new Field("Name", "Name")],
            DbSchema: "dbo",
            DbTable: "Products",
            Relations:
            [
                new Relation("OrderItems", "OrderItems", RelationType.Collection, [new RelationItem("Id", "ProductId")])
            ]),
        new Entity("OrderItems",
            [new Field("Id", "Id"), new Field("ProductId", "ProductId"), new Field("DiscountAmount", "DiscountAmount")],
            DbSchema: "dbo",
            DbTable: "OrderItems")
    ];

    [Test]
    public void AliasWhereBeforeSourceWhereGivesSameResult()
    {
        var rows = _db.QueryOqr("""
            Products:
              Select Id, Name, OrderItems.Count() CountAlias
              Where CountAlias > <2>
              Where Name = <abc>
            """).ToList();

        Assert.That(rows.Select(row => Convert.ToInt32(row["Id"])).OrderBy(id => id), Is.EqualTo(new[] { 1, 4 }));
        Assert.That(rows.All(row => row.ContainsKey("CountAlias")), Is.True,
            "The alias must remain in the projected output.");
    }

    [Test]
    public void SourceConjunctInsideAliasWhereIsSplitWhileOrStaysGrouped()
    {
        // Name = <xyz> OR CountAlias > <3> is one OR group; it must not be split across the two layers.
        Assert.That(ProductIds("""
            Products:
              Select Id, Name, OrderItems.Count() CountAlias
              Where Name = <xyz> OR CountAlias > <3>
            """), Is.EqualTo(new[] { 3, 4 }));

        Assert.That(ProductIds("""
            Products:
              Select Id, Name, OrderItems.Count() CountAlias
              Where Name = <abc> AND CountAlias > <2>
            """), Is.EqualTo(new[] { 1, 4 }));
    }

    [Test]
    public void ThreeWhereClausesMixingSourceAndAliasConditions()
    {
        Assert.That(ProductIds("""
            Products:
              Select Id, Name, OrderItems.Count() CountAlias
              Where Id <> <4>
              Where CountAlias >= <2>
              Where Name = <abc>
            """), Is.EqualTo(new[] { 1, 2 }));
    }

    [Test]
    public void SingleWhereWithAliasAndSourceConditionsKeepsExistingBehavior()
    {
        Assert.That(ProductIds("""
            Products:
              Select Id, Name, OrderItems.Count() CountAlias
              Where Name = <abc> AND CountAlias > <2>
            """), Is.EqualTo(new[] { 1, 4 }));
    }

    private int[] ProductIds(string oquery)
        => _db.QueryOqr(oquery).ToList()
            .Select(row => Convert.ToInt32(row["Id"]))
            .OrderBy(id => id)
            .ToArray();
}
