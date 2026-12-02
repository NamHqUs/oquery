namespace OQuery.UnitTest.Tests.Query.Execution;

public sealed class ProjectionExecutionTests : QueryTestBase
{
    public ProjectionExecutionTests(DbTarget target) : base(target) { }

    [TestCase(false)]
    [TestCase(true)]
    public async Task _01_Field_Primitive(bool useAsync)
    {
        string[] fields = ["Id", "Name", "Age", "Birthday", "IsMale"];
        var data = await Execute(_db.Query("User").Select(fields), useAsync);

        Assert.That(data.Count, Is.EqualTo(6));
        Assert.That(data[0].Keys.ToArray(), Is.EquivalentTo(fields));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task _02_Field_Lookup(bool useAsync)
    {
        var data = await Execute(_db.Query("User").Select("Id", "Name", "Manager.Name"), useAsync);

        string[] expectedValues = [
            "Alice - NULL",
            "Bob - Alice",
            "Charlie - Alice",
            "David - Bob",
            "Eve - David",
            "Frank - David"];
        var actualValues = data.Select(e => $"{e["Name"]} - {e["Manager.Name"] ?? "NULL"}").ToArray();
        Assert.That(actualValues, Is.EquivalentTo(expectedValues));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task _02_Field_Lookup_Lookup(bool useAsync)
    {
        var data = await Execute(
            _db.Query("User").Select("Id", "Name", "Manager.Name", "Manager.Manager.Name"),
            useAsync);

        string[] expectedValues = [
            "Alice - NULL - NULL",
            "Bob - Alice - NULL",
            "Charlie - Alice - NULL",
            "David - Bob - Alice",
            "Eve - David - Bob",
            "Frank - David - Bob"];
        var actualValues = data.Select(e => $"{e["Name"]} - {e["Manager.Name"] ?? "NULL"} - {e["Manager.Manager.Name"] ?? "NULL"}").ToArray();
        Assert.That(actualValues, Is.EquivalentTo(expectedValues));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task _02_Field_Wildcard_Lookup_And_NestedLookup(bool useAsync)
    {
        var data = await Execute(
            _db.Query("User").Select("Name", "Manager.*", "Manager.Manager.*").Where(e => e["Name"] == "Frank"),
            useAsync);

        Assert.That(data, Has.Count.EqualTo(1));
        Assert.That(data[0]["Manager.Name"], Is.EqualTo("David"));
        Assert.That(data[0]["Manager.Manager.Name"], Is.EqualTo("Bob"));
        Assert.That(data[0].Keys, Does.Contain("Manager.Manager.Age"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task _02_Field_NestedDataRecord(bool useAsync)
    {
        var query = _db.Query("User").Select(new Dictionary<string, object?>
        {
            { "Manager", new Dictionary<string, object?> { { "Name", "Manager.Name" } } }
        });

        var data = await Execute(query, useAsync);

        Assert.That(data.Select(record => record["Manager.Name"]), Is.EquivalentTo(
            new[] { null, "Alice", "Alice", "Bob", "David", "David" }));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task _02_Field_Lookup_Collection(bool useAsync)
    {
        var data = await Execute(
            _db.Query("User").Select("Id", "Name", "Manager.Name", "Manager.Members.Name"),
            useAsync);

        string[] expectedValues = [
            "Alice - NULL - NULL",
            "Bob - Alice - Bob",
            "Bob - Alice - Charlie",
            "Charlie - Alice - Bob",
            "Charlie - Alice - Charlie",
            "David - Bob - David",
            "Eve - David - Eve",
            "Eve - David - Frank",
            "Frank - David - Eve",
            "Frank - David - Frank"];
        var actualValues = data.Select(e => $"{e["Name"]} - {e["Manager.Name"] ?? "NULL"} - {e["Manager.Members.Name"] ?? "NULL"}").ToArray();
        Assert.That(actualValues, Is.EquivalentTo(expectedValues));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task _03_Field_Collection(bool useAsync)
    {
        var data = await Execute(_db.Query("User").Select("Name", "Members.Name"), useAsync);

        string[] expectedValues = [
            "Alice - Bob",
            "Alice - Charlie",
            "Bob - David",
            "Charlie - NULL",
            "David - Eve",
            "David - Frank",
            "Eve - NULL",
            "Frank - NULL"];
        var dataDict = data.ToDictionary(e => $"{e["Name"]} - {e["Members.Name"] ?? "NULL"}");
        foreach (var ele in expectedValues)
            Assert.That(dataDict.ContainsKey(ele), Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task _03_Field_Collection_Lookup(bool useAsync)
    {
        var data = await Execute(
            _db.Query("User").Select("Name", "Members.Name", "Members.Manager.Name"),
            useAsync);

        string[] expectedValues = [
            "Alice - Bob - Alice",
            "Alice - Charlie - Alice",
            "Bob - David - Bob",
            "Charlie - NULL - NULL",
            "David - Eve - David",
            "David - Frank - David",
            "Eve - NULL - NULL",
            "Frank - NULL - NULL"];
        var actualValues = data.Select(e => $"{e["Name"]} - {e["Members.Name"] ?? "NULL"} - {e["Members.Manager.Name"] ?? "NULL"}").ToArray();
        Assert.That(actualValues, Is.EquivalentTo(expectedValues));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task _03_Field_Collection_Collection(bool useAsync)
    {
        var data = await Execute(
            _db.Query("User").Select("Name", "Members.Name", "Members.Members.Name"),
            useAsync);

        string[] expectedValues = [
            "Alice - Bob - David",
            "Alice - Charlie - NULL",
            "Bob - David - Eve",
            "Bob - David - Frank",
            "Charlie - NULL - NULL",
            "David - Eve - NULL",
            "David - Frank - NULL",
            "Eve - NULL - NULL",
            "Frank - NULL - NULL"];
        var actualValues = data.Select(e => $"{e["Name"]} - {e["Members.Name"] ?? "NULL"} - {e["Members.Members.Name"] ?? "NULL"}").ToArray();
        Assert.That(actualValues, Is.EquivalentTo(expectedValues));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task _04_Field_Collection_Aggregate_Function(bool useAsync)
    {
        var data = await Execute(_db.Query("User").Select("Id", "Name", "Members.COUNT(Id)"), useAsync);

        string[] expectedValues = [
            "Alice - 2",
            "Bob - 1",
            "Charlie - 0",
            "David - 2",
            "Eve - 0",
            "Frank - 0"];
        var actualValues = data.Select(e => $"{e["Name"]} - {e["Members.COUNT(Id)"]}").ToArray();
        Assert.That(actualValues, Is.EquivalentTo(expectedValues));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task _10_Alias(bool useAsync)
    {
        Dictionary<string, object?> projection = new()
        {
            { "Id", "Id" },
            { "Name", "Name" },
            { "Manager-Name", "Manager.Name" },
            { "Manager-Manager-Name", "Manager.Manager.Name" },
        };
        var data = await Execute(_db.Query("User").Select(projection), useAsync);

        string[] expectedValues = [
            "Alice - NULL - NULL",
            "Bob - Alice - NULL",
            "Charlie - Alice - NULL",
            "David - Bob - Alice",
            "Eve - David - Bob",
            "Frank - David - Bob"];
        var actualValues = data.Select(e => $"{e["Name"]} - {e["Manager-Name"] ?? "NULL"} - {e["Manager-Manager-Name"] ?? "NULL"}").ToArray();
        Assert.That(actualValues, Is.EquivalentTo(expectedValues));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task _10_Alias_Compute(bool useAsync)
    {
        var query = _db.Query("User")
            .Select(e => new Dictionary<string, object?>
            {
                { "Id", "Id" },
                { "Manager-Name", e["Name"] + "." + e["Manager.Name"] },
            });
        var data = await Execute(query, useAsync);

        string[] expectedValues = [
            "NULL",
            "Bob.Alice",
            "Charlie.Alice",
            "David.Bob",
            "Eve.David",
            "Frank.David"];
        var actualValues = data.Select(e => e["Manager-Name"] ?? "NULL").ToArray();
        Assert.That(actualValues, Is.EquivalentTo(expectedValues));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task _20_Aggregate_Collection(bool useAsync)
    {
        var query = _db.Query("User")
            .Select(e => new Dictionary<string, object?>
            {
                { "Id", "Id" },
                { "Name", "Name" },
                { "Total-Members", e.Query("Members").Count("Id") },
            });
        var data = await Execute(query, useAsync);

        string[] expectedValues = [
            "Alice - 2",
            "Bob - 1",
            "Charlie - 0",
            "David - 2",
            "Eve - 0",
            "Frank - 0"];
        var actualValues = data.Select(e => $"{e["Name"]} - {e["Total-Members"]}").ToArray();
        Assert.That(actualValues, Is.EquivalentTo(expectedValues));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task _20_Aggregate_Lookup_Collection(bool useAsync)
    {
        var query = _db.Query("User")
            .Select(e => new Dictionary<string, object?>
            {
                { "Id", "Id" },
                { "Name", "Name" },
                { "Manager-Name", "Manager.Name" },
                { "Manager-Total-Members", e.Query("Manager.Members").Count("Id") },
            });
        var data = await Execute(query, useAsync);

        string[] expectedValues = [
            "Alice - NULL - 0",
            "Bob - Alice - 2",
            "Charlie - Alice - 2",
            "David - Bob - 1",
            "Eve - David - 2",
            "Frank - David - 2"];
        var actualValues = data.Select(e => $"{e["Name"]} - {e["Manager-Name"] ?? "NULL"} - {e["Manager-Total-Members"]}").ToArray();
        Assert.That(actualValues, Is.EquivalentTo(expectedValues));
    }

    // Each case runs through both the sync and async execution paths.
    private static Task<List<Dictionary<string, object?>>> Execute(IOQuery query, bool useAsync)
        => useAsync ? query.ToListAsync() : Task.FromResult(query.ToList());
}
