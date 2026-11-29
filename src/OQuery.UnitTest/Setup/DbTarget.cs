using System.Data;

namespace OQuery.UnitTest.Setup;

// One enabled DbType from the ConnectionStrings section of appsettings.json.
public sealed record DbTarget(
    string Name,
    string Provider,
    string ConnectionString,
    bool UsesSchemas,
    Func<ISqlDialect> CreateDialect)
{
    public override string ToString() => Name;

    public IDbConnection Open(string dataset) => TestDatabase.OpenTarget(this, dataset);
}
