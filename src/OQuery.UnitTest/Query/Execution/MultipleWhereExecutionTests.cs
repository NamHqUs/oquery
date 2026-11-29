using Microsoft.Data.Sqlite;
namespace OQuery.UnitTest.Tests.Query.Execution;

[TestFixture]
public sealed class MultipleWhereExecutionTests
{
    [Test]
    public void SourceOnlyWhereClausesAreAndedInTheBaseQuery()
    {
        using var connection = OpenSeededConnection();
        using var db = CreateEngine(connection);

        var sql = db.QueryOqr("""
            Products: Id, Name
              Where Name = <abc>
              Where Id > <1>
            """).ToSql().CommandText;

        Assert.That(sql, Does.Not.Match(@"AS q\d"), "Source-only predicates must not create a nested query.");
        Assert.That(ProductIds(db, """
            Products: Id, Name
              Where Name = <abc>
              Where Id > <1>
            """), Is.EqualTo(new[] { 2, 4 }));
    }

    [Test]
    public void SourceWhereBeforeAliasWhereFiltersAliasInOuterQuery()
    {
        using var connection = OpenSeededConnection();
        using var db = CreateEngine(connection);
        var oquery = """
            Products:
              Select Id, Name, OrderItems.Count() CountAlias
              Where Name = <abc>
              Where CountAlias > <2>
            """;

        Assert.That(ProductIds(db, oquery), Is.EqualTo(new[] { 1, 4 }));
        // The source predicate stays in the base query; only the alias predicate is applied in the outer query.
        Assert.That(db.QueryOqr(oquery).ToSql().CommandText,
            Does.Match(@"(?s)WHERE \(t0\.""Name"" = @p0\)\)\s+AS q0\s+WHERE \(q0\.""CountAlias"" > @p1\)"));
    }

    [Test]
    public void AliasWhereBeforeSourceWhereGivesSameResult()
    {
        using var connection = OpenSeededConnection();
        using var db = CreateEngine(connection);

        var rows = db.QueryOqr("""
            Products:
              Select Id, Name, OrderItems.Count() CountAlias
              Where CountAlias > <2>
              Where Name = <abc>
            """).ToList();

        Assert.That(rows.Select(row => Convert.ToInt32(row["Id"])), Is.EqualTo(new[] { 1, 4 }));
        Assert.That(rows.All(row => row.ContainsKey("CountAlias")), Is.True,
            "The alias must remain in the projected output.");
    }

    [Test]
    public void SourceConjunctInsideAliasWhereIsSplitWhileOrStaysGrouped()
    {
        using var connection = OpenSeededConnection();
        using var db = CreateEngine(connection);

        // Name = <xyz> OR CountAlias > <3> is one OR group; it must not be split across the two layers.
        Assert.That(ProductIds(db, """
            Products:
              Select Id, Name, OrderItems.Count() CountAlias
              Where Name = <xyz> OR CountAlias > <3>
            """), Is.EqualTo(new[] { 3, 4 }));

        Assert.That(ProductIds(db, """
            Products:
              Select Id, Name, OrderItems.Count() CountAlias
              Where Name = <abc> AND CountAlias > <2>
            """), Is.EqualTo(new[] { 1, 4 }));
    }

    [Test]
    public void ThreeWhereClausesMixingSourceAndAliasConditions()
    {
        using var connection = OpenSeededConnection();
        using var db = CreateEngine(connection);

        Assert.That(ProductIds(db, """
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
        using var connection = OpenSeededConnection();
        using var db = CreateEngine(connection);

        Assert.That(ProductIds(db, """
            Products:
              Select Id, Name, OrderItems.Count() CountAlias
              Where Name = <abc> AND CountAlias > <2>
            """), Is.EqualTo(new[] { 1, 4 }));
    }

    private static int[] ProductIds(OQueryEngine db, string oquery)
        => db.QueryOqr(oquery).ToList()
            .Select(row => Convert.ToInt32(row["Id"]))
            .OrderBy(id => id)
            .ToArray();

    private static OQueryEngine CreateEngine(SqliteConnection connection)
    {
        var metadata = new MetadataProvider(
        [
            new Entity("Products",
                [new Field("Id", "Id"), new Field("Name", "Name")],
                DbTable: "Products",
                Relations:
                [
                    new Relation("OrderItems", "OrderItems", RelationType.Collection, [new RelationItem("Id", "ProductId")])
                ]),
            new Entity("OrderItems",
                [new Field("Id", "Id"), new Field("ProductId", "ProductId"), new Field("DiscountAmount", "DiscountAmount")],
                DbTable: "OrderItems")
        ]);
        return new OQueryEngine(connection, metadata, new SqliteDialect());
    }

    // Product 1 has 3 items, product 2 has 2, product 3 has 1, product 4 has 4.
    private static SqliteConnection OpenSeededConnection()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE Products (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL);
            CREATE TABLE OrderItems (Id INTEGER PRIMARY KEY, ProductId INTEGER NOT NULL, DiscountAmount INTEGER NOT NULL);
            INSERT INTO Products (Id, Name) VALUES (1, 'abc'), (2, 'abc'), (3, 'xyz'), (4, 'abc');
            INSERT INTO OrderItems (Id, ProductId, DiscountAmount) VALUES
                (10, 1, 150), (11, 1, 50), (12, 1, 200),
                (20, 2, 10), (21, 2, 20),
                (30, 3, 500),
                (40, 4, 120), (41, 4, 130), (42, 4, 140), (43, 4, 0);
            """;
        command.ExecuteNonQuery();
        return connection;
    }
}
