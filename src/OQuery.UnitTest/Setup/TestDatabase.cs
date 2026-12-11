using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Sap.Data.Hana;
using System.Data;
using System.Text;
using System.Text.Json;

using OQuery;
using OQuery.UnitTest.Setup.DbInstances;

namespace OQuery.UnitTest.Setup;

public enum DbServerType
{
    Sqlite,
    SqlServer,
    Firebird,
    Postgres,
    Cockroach,
    MySql,
    Oracle,
    Db2
}
public sealed class TestDatabase
{
    private const string SCRIPTS_VERSION = "v1.5";
    private static readonly object oLock = new();

    public static IDbConnection GetDbConnection(DbServerType dbServerType = DbServerType.Sqlite)
        => dbServerType switch
        {
            DbServerType.Sqlite => CreateSqliteDbConnection(),
            DbServerType.SqlServer => CreateSqlServerDbConnection(),
            DbServerType.Postgres => CreatePostgresDbConnection(),
            DbServerType.Db2 => CreateDb2DbConnection(),
            _ => throw new ArgumentOutOfRangeException(nameof(dbServerType), dbServerType, null)
        };

    // Parallel fixtures can target the same server database, so seeding is serialized to avoid concurrent bootstraps.
    private static readonly object SeedLock = new();

    // Opens a configured DbType seeded with the dataset's script (unit-test or northstar-demo).
    public static IDbConnection OpenTarget(DbTarget target, string dataset)
    {
        var scripts = new[] { ResolveSeedScript(dataset, target.Provider) };
        var sqlServerScripts = new[]
        {
            ResolveSeedScript("northstar-demo", target.Provider),
            ResolveSeedScript("unit-test", target.Provider)
        };
        lock (SeedLock)
        {
            return target.Name switch
            {
                "Sqlite" => OpenSqlite(target.ConnectionString, scripts),
                "SqlServer" => CreateSqlServerInstance(target.ConnectionString, sqlServerScripts),
                "Postgres" => CreatePostgresInstance(target.ConnectionString, scripts),
                "Cockroach" => CreateCockroachInstance(target.ConnectionString, scripts),
                "MariaDb" => CreateMySqlInstance(target.ConnectionString, scripts),
                "Oracle" => CreateOracleInstance(target.ConnectionString, scripts),
                "Db2" => CreateDb2Instance(target.ConnectionString, scripts),
                "Firebird" => CreateFirebirdInstance(target.ConnectionString, scripts),
                "SapHana" => OpenSapHana(target.ConnectionString),
                _ => throw new ArgumentOutOfRangeException(nameof(target), target.Name, "No connection factory for this DbType."),
            };
        }
    }

    // Uses <dataset>.<provider>.sql; a dataset without a provider script falls back to the northstar-demo script.
    private static string ResolveSeedScript(string dataset, string provider)
    {
        var fileName = $"{dataset}.{provider}.sql";
        if (File.Exists(GetScriptPath(fileName)))
            return fileName;

        var fallback = $"northstar-demo.{provider}.sql";
        if (dataset == "unit-test" && File.Exists(GetScriptPath(fallback)))
            return fallback;

        throw new FileNotFoundException($"No seed script for dataset '{dataset}' and provider '{provider}'.", fileName);
    }

    private static IDbConnection OpenSqlite(string connectionString, string[] scriptNames)
    {
        var cn = new SqliteConnection(connectionString);
        cn.Open();

        var isExisted = ExecuteScalar<long>(
            cn,
            "SELECT EXISTS (SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'dbo.User')");
        if (isExisted != 1)
            ExecuteNonQuery(cn, LoadScript(scriptNames));

        return cn;
    }

    private static IDbConnection OpenSapHana(string connectionString)
    {
        var connection = new HanaConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SET SCHEMA \"NORTHSTAR\"";
        command.ExecuteNonQuery();
        return connection;
    }

    public static IDbConnection GetNorthStarSqliteConnection()
    {
        var cn = new SqliteConnection("Data Source=:memory:");
        cn.Open();

        var isExisted = ExecuteScalar<long>(
            cn,
            "SELECT EXISTS (SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'dbo.User')");
        if (isExisted != 1)
        {
            var script = new StringBuilder();
            script.Append(LoadScript("unit-test.sqlite.sql", "northstar-demo.sqlite.sql"));
            ExecuteNonQuery(cn, script.ToString());
        }

        return cn;
    }

    /// <summary>
    /// True when <c>ConnectionStrings:&lt;name&gt;</c> is configured in the test appsettings.json.
    /// Dialect test matrices use this to run only against databases that are available.
    /// </summary>
    public static bool HasConnectionString(string name)
        => !string.IsNullOrWhiteSpace(FindConnectionString(name));

    public static IDbConnection GetNorthStarPostgresConnection()
        => CreatePostgresInstance(GetConnectionString("Postgres"), "northstar-demo.postgres.sql");

    public static IDbConnection GetNorthStarCockroachConnection()
        => CreateCockroachInstance(GetConnectionString("Cockroach"), "northstar-demo.cockroach.sql");

    public static IDbConnection GetNorthStarSqliteDockerConnection()
    {
        var dockerRoot = Path.Combine(GetRepositoryRoot(), "oquery", "docker", "sqlite-data");
        // Each call ATTACHes the same databases, so the connection must not be pooled and reused.
        var cn = new SqliteConnection(
            $"Data Source={Path.Combine(dockerRoot, "main.db")};Pooling=False");
        cn.Open();

        var dataPath = dockerRoot.Replace("\\", "/", StringComparison.Ordinal);
        using var command = cn.CreateCommand();
        command.CommandText =
            $"ATTACH DATABASE '{dataPath}/hr.db' AS hr;" +
            $"ATTACH DATABASE '{dataPath}/sa.db' AS sa;" +
            $"ATTACH DATABASE '{dataPath}/he.db' AS he;" +
            $"ATTACH DATABASE '{dataPath}/in.db' AS \"in\";";
        command.ExecuteNonQuery();
        return cn;
    }

    public static IDbConnection GetNorthStarFirebirdConnection()
        => CreateFirebirdInstance(GetConnectionString("Firebird"), "northstar-demo.firebird.sql");

    public static IDbConnection GetNorthStarOracleConnection()
        => CreateOracleInstance(GetConnectionString("Oracle"), "northstar-demo.oracle.sql");

    public static IDbConnection GetNorthStarMariaConnection()
        => CreateMySqlInstance(GetConnectionString("MariaDb"), "northstar-demo.mariadb.sql");

    public static IDbConnection GetNorthStarSapHanaConnection()
    {
        var connection = new HanaConnection(GetConnectionString("SapHana"));
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SET SCHEMA \"NORTHSTAR\"";
        command.ExecuteNonQuery();
        return connection;
    }

    public static IDbConnection GetNorthStarDb2Connection()
        => CreateDb2Instance(GetConnectionString("Db2"), "northstar-demo.db2.sql");

    public static IDbConnection GetNorthStarSqlServerConnection()
        => CreateSqlServerDbConnection();

    private static IDbConnection CreateSqliteDbConnection()
    {
        var cn = new SqliteConnection("Data Source=:memory:");
        cn.Open();

        var isExisted = ExecuteScalar<long>(cn, 
            "SELECT EXISTS (SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'dbo.User')");

        if (isExisted != 1)
        {
            StringBuilder sb = new();
            sb.Append(LoadScript("unit-test.sqlite.sql"));
            ExecuteNonQuery(cn, sb.ToString());
        }

        return cn;
    }

    private static IDbConnection CreateSqlServerDbConnection()
        => CreateSqlServerInstance(
            GetConnectionString("SqlServer"),
            "unit-test.sqlserver.sql",
            "northstar-demo.sqlserver.sql");


    private static string GetSqlServerPassword()
        => Environment.GetEnvironmentVariable("SQLSERVER_PASSWORD")
            ?? "NoPassword123!";

    private static IDbConnection CreatePostgresDbConnection()
        => CreatePostgresInstance(GetConnectionString("Postgres"), "unit-test.postgres.sql");

    private static string GetConnectionString(string name)
        => FindConnectionString(name)
            ?? throw new InvalidOperationException(
                $"ConnectionStrings:{name} is not configured in appsettings.json.");

    private static string? FindConnectionString(string name)
    {
        using var settings = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "appsettings.json")),
            new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });

        return settings.RootElement.TryGetProperty("ConnectionStrings", out var connectionStrings)
            && connectionStrings.TryGetProperty(name, out var value)
                ? value.GetString()
                : null;
    }

    private static string GetPostgresPassword()
        => Environment.GetEnvironmentVariable("POSTGRES_PASSWORD")
            ?? "NoPassword123!";
    private static IDbConnection CreateDb2DbConnection()
        => GetNorthStarDb2Connection();

    private static IDbConnection CreateSqlServerInstance(
        string connectionString,
        params string[] scriptNames)
    {
        var sqlServerConnectionString = new SqlConnectionStringBuilder(connectionString)
        {
            Password = GetSqlServerPassword(),
            ConnectTimeout = 2
        }.ConnectionString;

        return OpenConnection(new SqlServerDbInstance(
            sqlServerConnectionString,
            GetScriptPaths(scriptNames),
            GetScriptVersion(scriptNames)));
    }

    private static IDbConnection CreatePostgresInstance(
        string connectionString,
        params string[] scriptNames)
        => OpenConnection(new PostgresDbInstance(
            connectionString,
            GetScriptPaths(scriptNames),
            GetScriptVersion(scriptNames)));

    private static IDbConnection CreateCockroachInstance(
        string connectionString,
        params string[] scriptNames)
        => OpenConnection(new CockroachDbInstance(
            connectionString,
            GetScriptPaths(scriptNames),
            GetScriptVersion(scriptNames)));

    private static IDbConnection CreateFirebirdInstance(
        string connectionString,
        params string[] scriptNames)
        => OpenConnection(new FirebirdDbInstance(
            connectionString,
            GetScriptPaths(scriptNames),
            GetScriptVersion(scriptNames)));

    private static IDbConnection CreateOracleInstance(
        string connectionString,
        params string[] scriptNames)
        => OpenConnection(new OracleDbInstance(
            connectionString,
            GetScriptPaths(scriptNames),
            GetScriptVersion(scriptNames)));

    private static IDbConnection CreateMySqlInstance(
        string connectionString,
        params string[] scriptNames)
        => OpenConnection(new MySqlDbInstance(
            connectionString,
            GetScriptPaths(scriptNames),
            GetScriptVersion(scriptNames)));

    private static IDbConnection CreateDb2Instance(
        string connectionString,
        params string[] scriptNames)
        => OpenConnection(new Db2DbInstance(
            connectionString,
            GetScriptPaths(scriptNames),
            GetScriptVersion(scriptNames)));

    private static IDbConnection OpenConnection(DbInstance instance)
    {
        var connection = instance.CreateDbConnection();
        if (connection.State != ConnectionState.Open)
            connection.Open();
        return connection;
    }

    private static string[] GetScriptPaths(IEnumerable<string> scriptNames)
        => scriptNames
            .Select(GetScriptPath)
            .ToArray();

    // Script files are named "<dataset>.<provider>.sql" and live under data-storage/<dataset>/scripts.
    private static string GetScriptPath(string fileName)
    {
        var dataset = fileName[..fileName.IndexOf('.', StringComparison.Ordinal)];
        return Path.Combine(GetDataStorageRoot(), dataset, "scripts", fileName);
    }

    private static string GetDataStorageRoot()
        => Path.Combine(GetRepositoryRoot(), "oquery", "data-storage");

    private static string GetRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "oquery", "data-storage")))
            directory = directory.Parent;

        return directory?.FullName
            ?? throw new DirectoryNotFoundException("Could not find oquery/data-storage above the test output folder.");
    }

    private static string GetScriptVersion(IEnumerable<string> scriptNames)
    {
        return SCRIPTS_VERSION;  // DON"T REMOVE THIS LINE, IT'S USED FOR TESTING PURPOSES
        //using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        //var root = new DirectoryInfo("../../../../../").FullName;

        //foreach (var scriptName in scriptNames)
        //{
        //    var path = Path.Combine(root, "data-storage", "scripts", scriptName);
        //    hash.AppendData(Encoding.UTF8.GetBytes(File.ReadAllText(path)));
        //}

        //return Convert.ToHexString(hash.GetHashAndReset());
    }


    private static string LoadScript(params string[] fileNames)
        => string.Join(Environment.NewLine, fileNames.Select(fileName => File.ReadAllText(GetScriptPath(fileName))));
    private static void ExecuteNonQuery(IDbConnection cn, string sql)
    {
        using var cmd = cn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static T ExecuteScalar<T>(IDbConnection cn, string sql)
    {
        using var cmd = cn.CreateCommand();
        cmd.CommandText = sql;
        return (T)cmd.ExecuteScalar()!;
    }
}
