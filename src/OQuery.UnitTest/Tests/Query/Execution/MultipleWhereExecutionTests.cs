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

    [Test]
    public void CountOverDistinct_MatchesGroupedDistinctCountPerPartition()
        => AssertCountOverDistinctMatchesGroupedCount(string.Empty, string.Empty);

    [Test]
    public void CountOverDistinct_AppliesWhereToWindowRows()
        => AssertCountOverDistinctMatchesGroupedCount("Where Id <> <4>", "Where ProductId <> <4>");

    // Each product's CountOver(distinct ...) must equal the distinct count of its items in an independent grouped query.
    private void AssertCountOverDistinctMatchesGroupedCount(string productsWhere, string itemsWhere)
    {
        var products = _db.QueryOqr(
                "Products:\n  Id,\n  CountOver(distinct OrderItems.DiscountAmount, Id) DistinctDiscounts\n" + productsWhere)
            .ToList();
        var expected = _db.QueryOqr(
                "OrderItems:\n  ProductId,\n  Count(distinct DiscountAmount) DistinctDiscounts\n" + itemsWhere)
            .ToList()
            .ToDictionary(row => Convert.ToInt32(row["ProductId"]), row => Convert.ToInt32(row["DistinctDiscounts"]));

        Assert.That(products, Is.Not.Empty);
        Assert.That(
            products.All(row => Convert.ToInt32(row["DistinctDiscounts"]) ==
                (expected.TryGetValue(Convert.ToInt32(row["Id"]), out var count) ? count : 0)),
            Is.True);
    }

    [Test]
    public void CountOverMultiplePartitionKeys_DistinctMatchesGroupedDistinctCount()
    {
        var products = _db.QueryOqr("""
            Products:
              Id,
              CountOver(distinct OrderItems.DiscountAmount, Id, Name) DistinctDiscounts
            """).ToList();
        var expected = _db.QueryOqr("""
            OrderItems:
              ProductId,
              Count(distinct DiscountAmount) DistinctDiscounts
            """).ToList()
            .ToDictionary(row => Convert.ToInt32(row["ProductId"]), row => Convert.ToInt32(row["DistinctDiscounts"]));

        Assert.That(products, Is.Not.Empty);
        Assert.That(
            products.All(row => Convert.ToInt32(row["DistinctDiscounts"]) ==
                (expected.TryGetValue(Convert.ToInt32(row["Id"]), out var count) ? count : 0)),
            Is.True);
    }

    [Test]
    public void CountOverMultiplePartitionKeys_PlainWindowMatchesGroupedCount()
    {
        var products = _db.QueryOqr("""
            Products:
              Id,
              CountOver(OrderItems.Id, Id, Name) ItemCount
            """).ToList();
        var expected = _db.QueryOqr("""
            OrderItems:
              ProductId,
              Count(Id) ItemCount
            """).ToList()
            .ToDictionary(row => Convert.ToInt32(row["ProductId"]), row => Convert.ToInt32(row["ItemCount"]));

        Assert.That(products, Is.Not.Empty);
        Assert.That(
            products.All(row => Convert.ToInt32(row["ItemCount"]) ==
                (expected.TryGetValue(Convert.ToInt32(row["Id"]), out var count) ? count : 0)),
            Is.True);
    }

    [Test]
    public void CountOverWithDistinctHeaderAndDottedProjectionComputesWindowOverDetailRows()
    {
        var rows = _db.QueryOqr("""
            Products: Distinct
              Id,
              OrderItems.DiscountAmount,
              CountOver(distinct OrderItems.Id, Id) ItemCount
            """).ToList();
        var expected = _db.QueryOqr("""
            OrderItems:
              ProductId,
              Count(Id) ItemCount
            """).ToList()
            .ToDictionary(row => Convert.ToInt32(row["ProductId"]), row => Convert.ToInt32(row["ItemCount"]));

        Assert.That(rows, Is.Not.Empty);
        Assert.That(
            rows.All(row => Convert.ToInt32(row["ItemCount"]) ==
                (expected.TryGetValue(Convert.ToInt32(row["Id"]), out var count) ? count : 0)),
            Is.True);
    }

    [Test]
    public void CollectionWindowReceiverResolvesItemsPathsAndRootAliasLikeExplicitWindow()
    {
        var rows = _db.QueryOqr("""
            p is Products:
              Id,
              OrderItems.CountOver(distinct DiscountAmount, p.Name) DistinctDiscounts,
              OrderItems.CountOver(distinct DiscountAmount + <0>, p.Name) ComputedDistinctDiscounts,
              CountOver(distinct OrderItems.DiscountAmount, Name) ExplicitDistinctDiscounts
            """).ToList();

        Assert.That(rows, Is.Not.Empty);
        Assert.That(
            rows.All(row => Equals(row["DistinctDiscounts"], row["ExplicitDistinctDiscounts"]) &&
                Equals(row["ComputedDistinctDiscounts"], row["ExplicitDistinctDiscounts"])),
            Is.True);
    }

    [Test]
    public void FluentCollectionWindowReceiverWithDistinctMatchesExplicitWindow()
    {
        var rows = _db.Query("Products")
            .Select(new Dictionary<string, object?>
            {
                ["Id"] = "Id",
                ["Receiver"] = "OrderItems.CountOver(distinct DiscountAmount, p.Name)",
                ["ComputedReceiver"] = "OrderItems.CountOver(distinct DiscountAmount + <0>, p.Name)",
                ["Explicit"] = "CountOver(distinct OrderItems.DiscountAmount, Name)",
            })
            .ToList();

        Assert.That(rows, Is.Not.Empty);
        Assert.That(
            rows.All(row => Equals(row["Receiver"], row["Explicit"]) &&
                Equals(row["ComputedReceiver"], row["Explicit"])),
            Is.True);
    }

    [Test]
    public void FluentCollectionWindowReceiverSupportsEveryWindowAggregate()
    {
        var rows = _db.Query("Products")
            .Select(new Dictionary<string, object?>
            {
                ["Id"] = "Id",
                ["CountReceiver"] = "OrderItems.CountOver(distinct DiscountAmount, p.Name)",
                ["CountExplicit"] = "CountOver(distinct OrderItems.DiscountAmount, Name)",
                ["SumReceiver"] = "OrderItems.SumOver(distinct DiscountAmount, p.Name)",
                ["SumExplicit"] = "SumOver(distinct OrderItems.DiscountAmount, Name)",
                ["MaxReceiver"] = "OrderItems.MaxOver(DiscountAmount, p.Name)",
                ["MaxExplicit"] = "MaxOver(OrderItems.DiscountAmount, Name)",
                ["MinReceiver"] = "OrderItems.MinOver(DiscountAmount, p.Name)",
                ["MinExplicit"] = "MinOver(OrderItems.DiscountAmount, Name)",
            })
            .ToList();

        Assert.That(rows, Is.Not.Empty);
        Assert.That(
            rows.All(row => Equals(row["CountReceiver"], row["CountExplicit"]) &&
                Equals(row["SumReceiver"], row["SumExplicit"]) &&
                Equals(row["MaxReceiver"], row["MaxExplicit"]) &&
                Equals(row["MinReceiver"], row["MinExplicit"])),
            Is.True);
    }

    [Test]
    public void DistinctWindowsWithSamePartitionShareOneDerivedTable()
    {
        var query = _db.Query("Products").Select(new Dictionary<string, object?>
        {
            ["Id"] = "Id",
            ["DistinctCount"] = "CountOver(distinct OrderItems.DiscountAmount, Id)",
            ["DistinctSum"] = "SumOver(distinct OrderItems.DiscountAmount, Id)",
            ["ByName"] = "CountOver(distinct OrderItems.DiscountAmount, Name)",
        });

        // Id and Name are two partitions, so the two Id windows share one derived table and Name gets another.
        Assert.That(query.ToSql().CommandText.Split("LEFT JOIN (").Length - 1, Is.EqualTo(2));

        var expectedCount = _db.QueryOqr("""
            OrderItems:
              ProductId,
              Count(distinct DiscountAmount) DistinctCount,
              Sum(distinct DiscountAmount) DistinctSum
            """).ToList()
            .ToDictionary(row => Convert.ToInt32(row["ProductId"]));
        var rows = query.ToList();

        Assert.That(rows, Is.Not.Empty);
        Assert.That(
            rows.All(row =>
            {
                var id = Convert.ToInt32(row["Id"]);
                return expectedCount.TryGetValue(id, out var expected)
                    ? Convert.ToInt32(row["DistinctCount"]) == Convert.ToInt32(expected["DistinctCount"]) &&
                      Convert.ToInt32(row["DistinctSum"]) == Convert.ToInt32(expected["DistinctSum"])
                    : Convert.ToInt32(row["DistinctCount"]) == 0;
            }),
            Is.True);
    }

    [Test]
    public void DistinctWindowsOnPartitionKeysCollapseToOneGroupedQuery()
    {
        var query = _db.QueryOqr("""
            Products: Distinct
              Id,
              CountOver(distinct OrderItems.DiscountAmount, Id) DistinctCount,
              SumOver(OrderItems.DiscountAmount, Id) Total
            """);

        var sql = query.ToSql().CommandText;
        Assert.That(sql, Does.Contain("GROUP BY"));
        Assert.That(sql, Does.Not.Contain("OVER"));
        Assert.That(sql.Split("LEFT JOIN (").Length - 1, Is.EqualTo(0));

        var expected = _db.QueryOqr("""
            OrderItems:
              ProductId,
              Count(distinct DiscountAmount) DistinctCount,
              Sum(DiscountAmount) Total
            """).ToList()
            .ToDictionary(row => Convert.ToInt32(row["ProductId"]));
        var rows = query.ToList();

        Assert.That(rows, Is.Not.Empty);
        Assert.That(
            rows.All(row =>
            {
                var id = Convert.ToInt32(row["Id"]);
                if (!expected.TryGetValue(id, out var item))
                    return Convert.ToInt32(row["DistinctCount"]) == 0 && row["Total"] is null;
                return Convert.ToInt32(row["DistinctCount"]) == Convert.ToInt32(item["DistinctCount"]) &&
                    Convert.ToInt32(row["Total"]) == Convert.ToInt32(item["Total"]);
            }),
            Is.True);
    }

    private int[] ProductIds(string oquery)
        => _db.QueryOqr(oquery).ToList()
            .Select(row => Convert.ToInt32(row["Id"]))
            .OrderBy(id => id)
            .ToArray();
}
