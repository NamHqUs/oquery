namespace OQuery.UnitTest.Tests.Query.Execution;

public sealed class TotalRecordsTests : QueryTestBase
{
    public TotalRecordsTests(DbTarget target) : base(target) { }

    [Test]
    public void ToListWithTotalReturnsTotalIgnoringPaging()
    {
        var query = _db.Query("User").Skip(2).TakeQuery(2);

        var (records, resultTotal) = query.ToListWithTotalRecords();

        Assert.That(records, Has.Count.EqualTo(2));
        Assert.That(resultTotal, Is.EqualTo(6));
    }

    [Test]
    public async Task ToListWithTotalAsyncReturnsTotalIgnoringPaging()
    {
        var query = _db.Query("User").Skip(2).TakeQuery(2);

        var (records, totalRecords) = await query.ToListWithTotalRecordsAsync();

        Assert.That(records, Has.Count.EqualTo(2));
        Assert.That(totalRecords, Is.EqualTo(6));
    }
}

public sealed class BoundedTotalRecordsTests : QueryTestBase
{
    public BoundedTotalRecordsTests(DbTarget target) : base(target) { }

    // Seed (unit-test): BoundedProbe holds exactly 1000 rows; BoundedProbeOverLimit holds 1001 rows.
    protected override IEnumerable<Entity> LoadEntities() =>
    [
        new Entity("BoundedProbe", [new Field("Id", "Id"), new Field("Name", "Name")], DbSchema: "dbo", DbTable: "BoundedProbe"),
        new Entity("BoundedProbeOverLimit", [new Field("Id", "Id"), new Field("Name", "Name")], DbSchema: "dbo", DbTable: "BoundedProbeOverLimit"),
    ];

    [Test]
    public void TotalRecordsIsBoundedAtOneThousandAndIgnoresPaging()
    {
        Assert.That(_db.Query("BoundedProbe").Select("Id").TakeQuery(10).ToList(), Has.Count.EqualTo(10));

        var query = _db.Query("BoundedProbe").Select("Id").Skip(500).TakeQuery(10);
        var (records, totalRecords) = query.ToListWithTotalRecords();

        Assert.That(records, Has.Count.EqualTo(10));
        Assert.That(totalRecords, Is.EqualTo(1000));
    }

    [Test]
    public async Task TotalRecordsBeyondOneThousandReturnsMinusOne()
    {
        var query = _db.Query("BoundedProbeOverLimit").Select("Id").Skip(500).TakeQuery(10);

        var (overLimitRecords, overLimitTotal) = await query.ToListWithTotalRecordsAsync();

        Assert.That(overLimitRecords, Has.Count.EqualTo(10));
        Assert.That(overLimitTotal, Is.EqualTo(-1));
    }
}

