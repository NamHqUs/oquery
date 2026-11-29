namespace OQuery.UnitTest.Tests.Query.Syntax;

public sealed class SqlDiagnosticsTests : QueryTestBase
{
    public SqlDiagnosticsTests(DbTarget target) : base(target) { }

    [Test]
    public void ToSqlExposesFilterParameterValues()
    {
        var sql = _db.Query("User")
            .Where(user => user["Birthday"] == new DateTime(2026, 1, 1))
            .ToSql();

        Assert.That(sql.Parameters, Has.Count.EqualTo(1));
        Assert.That(sql.Parameters[0].Value, Is.EqualTo(new DateTime(2026, 1, 1)));
    }
}
