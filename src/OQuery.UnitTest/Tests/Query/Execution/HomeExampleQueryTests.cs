namespace OQuery.UnitTest.Tests.Query.Execution;

public sealed class HomeExampleQueryTests : QueryTestBase
{
    public HomeExampleQueryTests(DbTarget target) : base(target) { }

    [Test]
    public void ScalarFieldAggregateFailsDuringTranslation()
    {
        Assert.That(
            () => _db.Query("User")
                .Select(e => new
                {
                    Invalid = e["Name"].Count()
                })
                .ToSql(),
            Throws.TypeOf<FormatException>()
                .With.Message.Contains("requires a collection relation"));

        Assert.That(
            () => _db.Query("User")
                .Select(e => new
                {
                    Invalid = e["Members.Age"].Sum()
                })
                .ToSql(),
            Throws.TypeOf<FormatException>()
                .With.Message.Contains("requires a collection relation"));
    }
}
