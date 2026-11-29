using OQuery.UnitTest.Setup;
using System.Data;

namespace OQuery.UnitTest;

// Runs once per DbType enabled in appsettings.json ConnectionStrings. Subclasses forward the target to this constructor.
[TestFixtureSource(typeof(DbTypeRegistry), nameof(DbTypeRegistry.EnabledTargets))]
public abstract class TestBase(DbTarget target)
{
    protected OQueryEngine _db = null!;
    protected ISqlDialect _sqlDialect = null!;
    protected IFunctionProvider _functionProvider = null!;
    protected IDbConnection Connection { get; private set; } = null!;

    protected DbTarget Target { get; } = target;

    [OneTimeSetUp]
    public void SetupOnce()
    {
        try
        {
            Connection = target.Open("unit-test");
        }
        catch (Exception exception)
        {
            Assert.Ignore($"{target.Name} database is not reachable: {exception.Message}");
        }

        var entities = LoadEntities()
            .Select(entity => target.UsesSchemas ? entity : entity with { DbSchema = null })
            .ToList();

        _sqlDialect = target.CreateDialect();
        IMetadataProvider metaProvider = new MetadataProvider(entities);
        _functionProvider = new FunctionProvider(_sqlDialect);
        _db = new OQueryEngine(Connection, metaProvider, _functionProvider, _sqlDialect);
    }

    // Metadata visible to the tests; subclasses replace the shared unit-test and northstar data.
    protected virtual IEnumerable<Entity> LoadEntities()
        => MetadataLoader.UnitTestData
            .Concat(MetadataLoader.NorthStarDemoData)
            .GroupBy(entity => entity.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.Last());

    [SetUp]
    public void Setup() => ResetDatabase();

    // Per-test database state. The shared seed is kept unless a subclass overrides this.
    protected virtual void ResetDatabase() { }

    [TearDown]
    public void TearDown()  { }

    [OneTimeTearDown]
    public void TearDownOnce()
    {
        _db?.Dispose();
    }
}
