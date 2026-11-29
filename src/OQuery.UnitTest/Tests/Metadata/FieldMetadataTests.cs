using OQuery.UnitTest.Setup;

namespace OQuery.UnitTest.Tests.Metadata;

public sealed class FieldMetadataTests : TestBase
{
    public FieldMetadataTests(DbTarget target) : base(target) { }

    [Test]
    public void RawSqlFieldRequiresPermissionForItsLogicalField()
    {
        var metadata = new MetadataProvider(
        [
            new Entity(
                "OrderLine",
                [
                    new Field("Quantity", "Quantity"),
                    new Field("LineTotal", "@Quantity", IsRawSql: true)
                ])
        ],
        new MetadataFieldAuthorizer(
            [new MetadataFieldPermission("OrderLine", ["Quantity"])],
            accessMode: AccessMode.Allow));
        var db = new OQueryEngine(Connection, metadata, _functionProvider, _sqlDialect);

        Assert.That(
            () => db.Query("OrderLine").Select("LineTotal").ToSql(),
            Throws.TypeOf<UnauthorizedAccessException>());
    }
}
