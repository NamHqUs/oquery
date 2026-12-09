namespace OQuery.UnitTest.Tests.Insert.Execution;

[NonParallelizable]
public sealed class InsertTest : InsertTestBase
{
    public InsertTest(DbTarget target) : base(target) { }

    private const string SampleInsert = """
        User: Manager.Name, SchoolId, Name, Age, Birthday
          Insert
            'Charlie', 2, 'Json, Smith', 34, '2001-01-01'
            'Eve', 2, 'Tom, Smith', 34, '2001-01-01'
        """;

    [Test]
    public void InsertResolvesLookupNameAndReturnsGeneratedKeys()
    {
        var result = _db.Insert(SampleInsert);

        Assert.Multiple(() =>
        {
            Assert.That(result.Ids.Select(key => Convert.ToInt32(key["Id"])),
                Is.EqualTo(ReadScalars<int>(Connection, "SELECT Id FROM Users ORDER BY Id")));
            Assert.That(ReadScalars<int>(Connection, "SELECT ManagerId FROM Users ORDER BY Id"), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(ReadScalars<string>(Connection, "SELECT Name FROM Users ORDER BY Id"),
                Is.EqualTo(new[] { "Json, Smith", "Tom, Smith" }));
        });
    }

    [Test]
    public void InsertBatchesManyRowsAndReturnsKeysInRowOrder()
    {
        var rows = string.Join("\n", Enumerable.Range(1, 200).Select(i => $"    'Charlie', 2, 'Person {i}', {i}, '2001-01-01'"));

        var result = _db.Insert($"User: Manager.Name, SchoolId, Name, Age, Birthday\n  Insert\n{rows}");

        var ids = ReadScalars<int>(Connection, "SELECT Id FROM Users ORDER BY Id");
        Assert.Multiple(() =>
        {
            Assert.That(result.Ids.Select(key => Convert.ToInt32(key["Id"])), Is.EqualTo(ids));
            Assert.That(ids, Has.Count.EqualTo(200));
            Assert.That(ReadScalars<string>(Connection, "SELECT Name FROM Users ORDER BY Id").Last(), Is.EqualTo("Person 200"));
        });
    }

    [Test]
    public void DuplicateLookupNameThrowsAndInsertsNothing()
    {
        Execute($"INSERT INTO {Table("Managers")} (Id, Name, Age) VALUES (3, 'Charlie', 60)");

        var ex = Assert.Throws<InvalidOperationException>(() => _db.Insert(SampleInsert));

        Assert.That(ex!.Message, Does.Contain("more than one 'Managers' row matches"));
        Assert.That(ReadScalars<int>(Connection, "SELECT COUNT(*) FROM Users"), Is.EqualTo(new[] { 0 }));
    }

    [Test]
    public void UnknownLookupNameThrowsAndInsertsNoRows()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => _db.Insert("""
            User: Manager.Name, SchoolId, Name, Age, Birthday
              Insert
                'Charlie', 2, 'Json, Smith', 34, '2001-01-01'
                'Nobody', 2, 'Tom, Smith', 34, '2001-01-01'
            """));

        Assert.That(ex!.Message, Does.Contain("no 'Managers' row matches"));
        Assert.That(ReadScalars<int>(Connection, "SELECT COUNT(*) FROM Users"), Is.EqualTo(new[] { 0 }));
    }

    [Test]
    public void InsertStoresExplicitIdentityValue()
    {
        var result = _db.Insert("""
            User: Id, ManagerId, SchoolId, Name, Age, Birthday
              Insert
                7, 1, 2, 'Test', 22, '1995-03-03 00:00'
            """);

        Assert.Multiple(() =>
        {
            Assert.That(result.Ids.Select(key => Convert.ToInt32(key["Id"])), Is.EqualTo(new[] { 7 }));
            Assert.That(ReadScalars<int>(Connection, "SELECT Id FROM Users"), Is.EqualTo(new[] { 7 }));
        });
    }

    [Test]
    public void InsertWritesRootFieldsWithoutLookup()
    {
        _db.Insert("""
            User: ManagerId, SchoolId, Name, Age, Birthday
              Insert
                2, 7, 'Ann', 30, '1999-05-05'
            """);

        Assert.Multiple(() =>
        {
            Assert.That(ReadScalars<int>(Connection, "SELECT ManagerId FROM Users"), Is.EqualTo(new[] { 2 }));
            Assert.That(ReadScalars<string>(Connection, "SELECT Name FROM Users"), Is.EqualTo(new[] { "Ann" }));
        });
    }
}
