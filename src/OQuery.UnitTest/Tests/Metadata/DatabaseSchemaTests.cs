namespace OQuery.UnitTest.Tests.Metadata;

[TestFixture]
public sealed class DatabaseSchemaTests
{
    [Test]
    public void SqliteSchemaLoadSeparatesViewsFromTables()
    {
        using var loader = new SqliteDbSchemaLoader("Data Source=:memory:", []);
        using (var connection = loader.CreateDbConnection())
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE Orders (Id INTEGER PRIMARY KEY, Total DECIMAL NOT NULL);
                CREATE VIEW OrderSummary AS SELECT COUNT(*) AS OrderCount FROM Orders;
                """;
            command.ExecuteNonQuery();
        }

        var schema = loader.LoadSchema();

        Assert.That(schema.Tables.Select(table => table.Name), Does.Contain("Orders"));
        Assert.That(schema.Views.Select(view => view.Name), Does.Contain("OrderSummary"));
        Assert.That(schema.Tables.Select(table => table.Name), Does.Not.Contain("OrderSummary"));
        Assert.That(loader.GetTableData("OrderSummary").Columns, Does.Contain("OrderCount"));
    }
}
