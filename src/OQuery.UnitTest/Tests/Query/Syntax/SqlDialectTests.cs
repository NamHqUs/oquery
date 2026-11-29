using Microsoft.Data.Sqlite;

namespace OQuery.UnitTest.Tests.Query.Syntax;

public sealed class SqlDialectTests : QueryTestBase
{
    public SqlDialectTests(DbTarget target) : base(target) { }

    [Test]
    public void EntityUsesLogicalNameAsDefaultPhysicalTableName()
    {
        var entity = new Entity("User", []);

        Assert.That(entity.Name, Is.EqualTo("User"));
        Assert.That(entity.DbTable, Is.EqualTo("User"));
        Assert.That(entity.IsRawSql, Is.False);
    }

    [Test]
    public void RawSqlEntityFlagPreservesItsLogicalName()
    {
        var entity = new Entity(Name: "Users", Fields: [], IsRawSql: true, DbTable: "Users");

        Assert.That(entity.Name, Is.EqualTo("Users"));
        Assert.That(entity.DbTable, Is.EqualTo("Users"));
    }

    [Test]
    public void SqlDialectValidatesGeneratedStatementsBeforeExecution()
    {
        var metadata = new MetadataProvider(
        [
            new Entity(
                "User",
                [
                    new Field("Id", "Id"),
                    new Field("Injected", "Id, DELETE FROM User", IsRawSql: true)
                ])
        ]);
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE \"User\" (\"Id\" INTEGER);";
            command.ExecuteNonQuery();
        }

        using var db = new OQueryEngine(connection, metadata, new SqliteDialect());

        Assert.That(
            () => db.Query("User").Select("Injected").ToList(),
            Throws.ArgumentException);
    }

    [Test]
    public void EntityKeepsLogicalAndPhysicalNamesIndependentWhenBothAreProvided()
    {
        var entity = new Entity(Name: "Student", Fields: [], IsRawSql: true, DbTable: "[User]");

        Assert.That(entity.Name, Is.EqualTo("Student"));
        Assert.That(entity.DbTable, Is.EqualTo("[User]"));
    }

    [Test]
    public void PagedQueryReturnsRowsAfterSkip()
    {
        var expected = _db.Query("User").Select("Id").OrderBy("Id").ToList()
            .Skip(1)
            .Select(record => Convert.ToInt64(record["Id"]))
            .ToArray();
        var actual = _db.Query("User").Select("Id").OrderBy("Id").Skip(1).ToList()
            .Select(record => Convert.ToInt64(record["Id"]))
            .ToArray();

        Assert.That(actual, Is.EqualTo(expected));
    }
}
