using OQuery.Operations.Modify;

namespace OQuery.UnitTest.Tests.Update.Execution;

[NonParallelizable]
public sealed class UpdateTest : UpdateTestBase
{
    public UpdateTest(DbTarget target) : base(target) { }

    [Test]
    public void UpdateChangesOnlyRowsSelectedByWhere()
    {
        var affected = _db.Query("Sellers")
            .Where(seller => seller["Id"] == 1)
            .Update(new Dictionary<string, object?> { ["Name"] = "Ann Updated" });

        Assert.That(affected, Is.EqualTo(1));
        Assert.That(ReadScalars<string>(Connection, "SELECT Name FROM Sellers ORDER BY Id"),
            Is.EqualTo(new[] { "Ann Updated", "Ben", "Cy" }));
    }

    [Test]
    public void CollectionRelationUpdateRequiresConfirmationAndChangesChildRows()
    {
        var query = _db.Query("Sellers").Where(seller => seller["Department.Name"] == "HR");
        var values = new Dictionary<string, object?> { ["Members.Salary"] = 999 };

        var ex = Assert.Throws<UpdateConfirmationRequiredException>(() => query.Update(values));
        Assert.That(ex!.Reasons.Single(), Does.Contain("'Members' is a collection relation"));
        Assert.That(ReadScalars<int>(Connection, "SELECT Salary FROM Members ORDER BY Id"),
            Is.EqualTo(new[] { 100, 200, 300, 400 }));

        Assert.That(query.Update(values, confirmMultipleRows: true), Is.EqualTo(3));
        Assert.That(ReadScalars<int>(Connection, "SELECT Salary FROM Members ORDER BY Id"),
            Is.EqualTo(new[] { 999, 999, 999, 400 }));
    }

    [Test]
    public void CollectionRelationUpdateRequiresConfirmationEvenForOneChildRow()
    {
        var query = _db.Query("Sellers").Where(seller => seller["Id"] == 3);
        var values = new Dictionary<string, object?> { ["Members.Salary"] = 500 };

        Assert.Throws<UpdateConfirmationRequiredException>(() => query.Update(values));
        Assert.That(ReadScalars<int>(Connection, "SELECT Salary FROM Members ORDER BY Id"),
            Is.EqualTo(new[] { 100, 200, 300, 400 }));

        Assert.That(query.Update(values, confirmMultipleRows: true), Is.EqualTo(1));
        Assert.That(ReadScalars<int>(Connection, "SELECT Salary FROM Members ORDER BY Id"),
            Is.EqualTo(new[] { 100, 200, 300, 500 }));
    }

    [Test]
    public void MultiTargetUpdateChangesRootAndLookupWithoutConfirmation()
    {
        var affected = _db.Query("Sellers")
            .Where(seller => seller["Id"] == 2)
            .Update(new Dictionary<string, object?> { ["Name"] = "Test", ["Manager.Age"] = 123 });

        Assert.That(affected, Is.EqualTo(2));
        Assert.That(ReadScalars<string>(Connection, "SELECT Name FROM Sellers ORDER BY Id"),
            Is.EqualTo(new[] { "Ann", "Test", "Cy" }));
        Assert.That(ReadScalars<int>(Connection, "SELECT Age FROM Managers ORDER BY Id"),
            Is.EqualTo(new[] { 123, 50 }));
    }

    [Test]
    public void MultiTargetUpdateRollsBackEveryTargetWhenOneFails()
    {
        var query = _db.Query("Sellers").Where(seller => seller["Id"] == 2);
        var values = new Dictionary<string, object?> { ["Name"] = "Test", ["Manager.Age"] = null };

        Assert.That(() => query.Update(values), Throws.Exception);

        Assert.That(ReadScalars<string>(Connection, "SELECT Name FROM Sellers ORDER BY Id"),
            Is.EqualTo(new[] { "Ann", "Ben", "Cy" }));
        Assert.That(ReadScalars<int>(Connection, "SELECT Age FROM Managers ORDER BY Id"),
            Is.EqualTo(new[] { 40, 50 }));
    }

    [Test]
    public void BatchRunsEveryUpdateAndReturnsCountsPerUpdate()
    {
        var first = _db.Query("Sellers").Where(seller => seller["Id"] == 1);
        var second = _db.Query("Sellers").Where(seller => seller["Id"] == 2);

        var counts = FluentQueryExtensions.UpdateBatch(
        [
            (first, new Dictionary<string, object?> { ["Name"] = "Ann Batch" }),
            (second, new Dictionary<string, object?> { ["Name"] = "Ben Batch" }),
        ]);

        Assert.That(counts, Is.EqualTo(new[] { 1, 1 }));
        Assert.That(ReadScalars<string>(Connection, "SELECT Name FROM Sellers ORDER BY Id"),
            Is.EqualTo(new[] { "Ann Batch", "Ben Batch", "Cy" }));
    }

    [Test]
    public void BatchWithConfirmationRequiredItemChangesNothing()
    {
        var root = _db.Query("Sellers").Where(seller => seller["Id"] == 1);
        var collection = _db.Query("Sellers").Where(seller => seller["Department.Name"] == "HR");

        Assert.Throws<UpdateConfirmationRequiredException>(() => FluentQueryExtensions.UpdateBatch(
        [
            (root, new Dictionary<string, object?> { ["Name"] = "Changed" }),
            (collection, new Dictionary<string, object?> { ["Members.Salary"] = 999 }),
        ]));

        Assert.That(ReadScalars<string>(Connection, "SELECT Name FROM Sellers ORDER BY Id"),
            Is.EqualTo(new[] { "Ann", "Ben", "Cy" }));
    }

    [Test]
    public void UpdateWithoutWhereRequiresConfirmation()
    {
        var query = _db.Query("Sellers");
        var values = new Dictionary<string, object?> { ["Name"] = "X" };

        var ex = Assert.Throws<UpdateConfirmationRequiredException>(() => query.Update(values));
        Assert.That(ex!.Reasons.Single(), Does.Contain("No Where clause"));
        Assert.That(ReadScalars<string>(Connection, "SELECT Name FROM Sellers ORDER BY Id"),
            Is.EqualTo(new[] { "Ann", "Ben", "Cy" }));

        Assert.That(query.Update(values, confirmMultipleRows: true), Is.EqualTo(3));
        Assert.That(ReadScalars<string>(Connection, "SELECT Name FROM Sellers ORDER BY Id"),
            Is.EqualTo(new[] { "X", "X", "X" }));
    }

    [Test]
    public void UpdateWithoutWhereOnLookupRequiresConfirmation()
    {
        var ex = Assert.Throws<UpdateConfirmationRequiredException>(() =>
            _db.Query("Sellers").Update(new Dictionary<string, object?> { ["Manager.Age"] = 1 }));

        Assert.That(ex!.Reasons.Single(), Does.Contain("No Where clause"));
        Assert.That(ReadScalars<int>(Connection, "SELECT Age FROM Managers ORDER BY Id"),
            Is.EqualTo(new[] { 40, 50 }));
    }

    [Test]
    public void UpdateWithoutWhereOnSameEntityTwiceReportsReasonOnce()
    {
        var ex = Assert.Throws<UpdateConfirmationRequiredException>(() =>
            _db.Query("Sellers").Update(new Dictionary<string, object?> { ["Name"] = "X", ["Mentor.Name"] = "Y" }));

        Assert.That(ex!.Reasons.Single(), Does.Contain("No Where clause"));
    }

    [Test]
    public void OQueryUpdateClauseChangesRowsSelectedByWhere()
    {
        var affected = _db.Update("""
            Sellers:
            Where Department.Name = <HR>
            Update
              Members.Salary = 999
            """, confirmMultipleRows: true);

        Assert.That(affected, Is.EqualTo(3));
        Assert.That(ReadScalars<int>(Connection, "SELECT Salary FROM Members ORDER BY Id"),
            Is.EqualTo(new[] { 999, 999, 999, 400 }));
    }

    [Test]
    public void OQueryMultiTargetUpdateChangesRootAndLookupInOneTransaction()
    {
        var affected = _db.Update("""
            Sellers: *, Manager.Name
            Where Id = 2
            Update
              Name = <Test>
              Manager.Age = 123
            """);

        Assert.That(affected, Is.EqualTo(2));
        Assert.That(ReadScalars<string>(Connection, "SELECT Name FROM Sellers ORDER BY Id"),
            Is.EqualTo(new[] { "Ann", "Test", "Cy" }));
        Assert.That(ReadScalars<int>(Connection, "SELECT Age FROM Managers ORDER BY Id"),
            Is.EqualTo(new[] { 123, 50 }));
    }

    [Test]
    public void OQueryUpdateRejectsUnquotedTextValues()
    {
        Assert.That(
            () => _db.Update("""
                Sellers:
                Where Id = 1
                Update
                  Name = Ann
                """),
            Throws.TypeOf<FormatException>().With.Message.Contains("angle brackets"));
    }
}
