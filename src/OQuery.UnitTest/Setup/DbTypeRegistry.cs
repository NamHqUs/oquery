using System.Text.Json;

namespace OQuery.UnitTest.Setup;

// Enabled DbTypes are the non-empty keys of ConnectionStrings in appsettings.json. A commented-out key is disabled.
// This is the only place that maps a config key to a dialect; tests receive DbTarget values and never name a DbType.
public static class DbTypeRegistry
{
    private static readonly IReadOnlyDictionary<string, (string Provider, bool UsesSchemas, Func<ISqlDialect> CreateDialect)> Providers =
        new Dictionary<string, (string, bool, Func<ISqlDialect>)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Sqlite"] = ("sqlite", true, () => new SqliteDialect()),
            ["SqlServer"] = ("sqlserver", true, () => new SqlServerDialect()),
            ["Postgres"] = ("postgres", true, () => new PostgresDialect()),
            ["Cockroach"] = ("cockroach", true, () => new CockroachDialect()),
            ["MariaDb"] = ("mariadb", false, () => new MariaDialect()),
            ["Oracle"] = ("oracle", false, () => new OracleDialect()),
            ["Db2"] = ("db2", true, () => new Db2Dialect()),
            ["Firebird"] = ("firebird", false, () => new FirebirdDialect()),
            ["SapHana"] = ("saphana", false, () => new SapHanaDialect()),
        };

    public static IEnumerable<DbTarget> EnabledTargets()
    {
        using var settings = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "appsettings.json")),
            new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });

        if (!settings.RootElement.TryGetProperty("ConnectionStrings", out var connectionStrings))
            yield break;

        foreach (var entry in connectionStrings.EnumerateObject())
        {
            var connectionString = entry.Value.GetString();
            if (string.IsNullOrWhiteSpace(connectionString))
                continue;

            if (!Providers.TryGetValue(entry.Name, out var provider))
                throw new InvalidDataException($"ConnectionStrings:{entry.Name} has no DbType registered in DbTypeRegistry.");

            yield return new DbTarget(entry.Name, provider.Provider, connectionString, provider.UsesSchemas, provider.CreateDialect);
        }
    }
}
