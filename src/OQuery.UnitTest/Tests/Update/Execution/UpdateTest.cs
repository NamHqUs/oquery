using OQuery.Operations.Modify;

namespace OQuery.UnitTest.Tests.Update.Execution;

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
    public void RelationPathUpdateTargetsChildRowsOfMatchingParents()
    {
        var query = _db.Query("Sellers").Where(seller => seller["Department.Name"] == "HR");
        var values = new Dictionary<string, object?> { ["Members.Salary"] = 999 };

        var ex = Assert.Throws<MultiRowUpdateConfirmationRequiredException>(() => query.Update(values));
        Assert.That(ex!.RowCount, Is.EqualTo(3));
        Assert.That(ReadScalars<int>(Connection, "SELECT Salary FROM Members ORDER BY Id"),
            Is.EqualTo(new[] { 100, 200, 300, 400 }));

        Assert.That(query.Update(values, confirmMultipleRows: true), Is.EqualTo(3));
        Assert.That(ReadScalars<int>(Connection, "SELECT Salary FROM Members ORDER BY Id"),
            Is.EqualTo(new[] { 999, 999, 999, 400 }));
    }

    [Test]
    public void SingleRelationRowUpdateDoesNotRequireConfirmation()
    {
        var affected = _db.Query("Sellers")
            .Where(seller => seller["Id"] == 3)
            .Update(new Dictionary<string, object?> { ["Members.Salary"] = 500 });

        Assert.That(affected, Is.EqualTo(1));
        Assert.That(ReadScalars<int>(Connection, "SELECT Salary FROM Members ORDER BY Id"),
            Is.EqualTo(new[] { 100, 200, 300, 500 }));
    }

    [Test]
    public void UpdateWithoutWhereIsRejected()
    {
        Assert.That(
            () => _db.Query("Sellers").Update(new Dictionary<string, object?> { ["Name"] = "X" }),
            Throws.InvalidOperationException.With.Message.Contains("requires a Where clause"));
        Assert.That(ReadScalars<string>(Connection, "SELECT Name FROM Sellers ORDER BY Id"),
            Is.EqualTo(new[] { "Ann", "Ben", "Cy" }));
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
