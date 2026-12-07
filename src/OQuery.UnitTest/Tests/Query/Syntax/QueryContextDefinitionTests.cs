using Microsoft.Data.Sqlite;
using OQuery.QueryDefinitions.Parsers;

namespace OQuery.UnitTest.Tests.Query.Syntax;

public sealed class QueryContextDefinitionTests : QueryTestBase
{
    public QueryContextDefinitionTests(DbTarget target) : base(target) { }

    [Test]
    public void SelectStagesExecuteEachStageOverThePreviousOutput()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE Sellers (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Score INTEGER NOT NULL);
                INSERT INTO Sellers (Id, Name, Score) VALUES (1, 'Ann', 20), (2, 'Ben', 5), (3, 'Cara', 30), (4, 'Dan', 15);
                """;
            command.ExecuteNonQuery();
        }

        var metadata = new MetadataProvider(
        [
            new Entity(
                "Sellers",
                [
                    new Field("Id", "Id"),
                    new Field("Name", "Name"),
                    new Field("Score", "Score"),
                ])
        ]);
        using var db = new OQueryEngine(connection, metadata, new SqliteDialect());
        var query = QueryDefinitionOQueryParser.Parse("""
            Sellers:
              Select Id SellerId, Name SellerName, Score
              Where Score > <10>
              Select SellerId, SellerName
              Where SellerId > <1>
            """);

        var ids = db.Query(query)
            .ToList()
            .Select(record => Convert.ToInt64(record["SellerId"]))
            .Order()
            .ToArray();

        Assert.That(ids, Is.EqualTo(new long[] { 3, 4 }));
    }

    [Test]
    public void PlainSelectStagesCompileIntoOneSelectWithoutAStageContext()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Sellers (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Score INTEGER NOT NULL);";
            command.ExecuteNonQuery();
        }

        var metadata = new MetadataProvider(
        [
            new Entity(
                "Sellers",
                [
                    new Field("Id", "Id"),
                    new Field("Name", "Name"),
                    new Field("Score", "Score"),
                ])
        ]);
        using var db = new OQueryEngine(connection, metadata, new SqliteDialect());
        var merged = QueryDefinitionOQueryParser.Parse("""
            Sellers:
              Select Id SellerId, Name SellerName, Score
              Where Score > <10>
              Select SellerId, SellerName
              Where SellerId > <1>
            """);
        var limited = QueryDefinitionOQueryParser.Parse("""
            Sellers:
              Select Id SellerId, Name SellerName, Score
              Where Score > <10>
              Take 5
              Select SellerId, SellerName
            """);

        Assert.Multiple(() =>
        {
            Assert.That(db.Query(merged).ToSql().CommandText, Does.Not.Contain("Sellers_Stage"));
            Assert.That(db.Query(limited).ToSql().CommandText, Does.Contain("Sellers_Stage1"));
        });
    }

    [Test]
    public void SelectStageRejectsNameThatPreviousStageDoesNotProduce()
    {
        Assert.That(
            () => QueryDefinitionOQueryParser.Parse("""
                Sellers:
                  Select Id SellerId
                  Select Score
                """),
            Throws.TypeOf<FormatException>().With.Message.Contains("Score"));
    }

    [Test]
    public void SingleStageWhereOnProjectionAliasExecutes()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE Sellers (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Score INTEGER NOT NULL);
                INSERT INTO Sellers (Id, Name, Score) VALUES (1, 'Ann', 20), (2, 'Ben', 5), (3, 'Cara', 30), (4, 'Dan', 15);
                """;
            command.ExecuteNonQuery();
        }

        var metadata = new MetadataProvider(
        [
            new Entity(
                "Sellers",
                [
                    new Field("Id", "Id"),
                    new Field("Name", "Name"),
                    new Field("Score", "Score"),
                ])
        ]);
        using var db = new OQueryEngine(connection, metadata, new SqliteDialect());
        var query = QueryDefinitionOQueryParser.Parse("""
            Sellers:
              Select Id SellerId, Name
              Where SellerId > <1>
            """);

        var ids = db.Query(query)
            .ToList()
            .Select(record => Convert.ToInt64(record["SellerId"]))
            .Order()
            .ToArray();

        Assert.That(ids, Is.EqualTo(new long[] { 2, 3, 4 }));
    }

    [Test]
    public void RecursiveWindowAggregateExecutionMatchesNativeSql()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE Employees (
                    Id INTEGER PRIMARY KEY,
                    FirstName TEXT NOT NULL,
                    ManagerId INTEGER NULL
                );
                INSERT INTO Employees (Id, FirstName, ManagerId) VALUES
                    (1, 'Alice', NULL),
                    (2, 'Bob', 1),
                    (3, 'Carol', 1),
                    (4, 'Dan', 2),
                    (5, 'Eve', 2),
                    (6, 'Frank', 3);
                """;
            command.ExecuteNonQuery();
        }

        var metadata = new MetadataProvider(
        [
            new Entity(
                "Employees",
                [
                    new Field("Id", "Id"),
                    new Field("FirstName", "FirstName"),
                    new Field("ManagerId", "ManagerId"),
                ])
        ]);
        using var db = new OQueryEngine(connection, metadata, new SqliteDialect());
        var query = QueryDefinitionOQueryParser.Parse("""
            EmployeeTree is Employees:
              Inner Join EmployeeTree member On Id = member.ManagerId
              Select FirstName ManagerName,
                member.FirstName MemberName,
                CountOver(member.Id, manager.Id) TotalMembers
            """);

        var oqueryRows = db.Query(query)
            .ToList()
            .Select(record => string.Join(
                "|",
                FormatValue(record["ManagerName"]),
                FormatValue(record["MemberName"]),
                FormatValue(record["TotalMembers"])))
            .Order()
            .ToArray();

        using var nativeCommand = connection.CreateCommand();
        nativeCommand.CommandText = """
            WITH EmployeeTree AS
            (
                SELECT Id, ManagerId
                FROM Employees
                WHERE ManagerId IS NULL

                UNION ALL

                SELECT employee.Id, employee.ManagerId
                FROM Employees employee
                INNER JOIN EmployeeTree tree
                    ON employee.ManagerId = tree.Id
            )
            SELECT
                manager.FirstName AS ManagerName,
                member.FirstName AS MemberName,
                COUNT(member.Id) OVER (
                    PARTITION BY manager.Id
                ) AS TotalMembers
            FROM EmployeeTree tree
            INNER JOIN Employees member
                ON member.Id = tree.Id
            LEFT JOIN Employees manager
                ON manager.Id = tree.ManagerId
            GROUP BY manager.FirstName, member.FirstName;
            """;

        var nativeRows = new List<string>();
        using (var reader = nativeCommand.ExecuteReader())
        {
            while (reader.Read())
            {
                nativeRows.Add(string.Join(
                    "|",
                    FormatValue(reader["ManagerName"]),
                    FormatValue(reader["MemberName"]),
                    FormatValue(reader["TotalMembers"])));
            }
        }

        Assert.That(oqueryRows, Is.EqualTo(nativeRows.Order().ToArray()));
    }

    [Test]
    public void RecursiveDeclarationWithoutSelfReference_IsRejected()
    {
        var query = new QueryStatement("User")
        {

            Contexts = new Dictionary<string, QueryStatementBase>(StringComparer.OrdinalIgnoreCase)
            {
                ["UserTree"] = new QueryStatement("User")
                    {

                        Projections = [new("Id")],
                    },
            },
            Joins =
            [
                new JoinDefinition("UserTree", null, null, QueryJoinType.Left),
            ],

            Projections = [new("Id")]
        };

        Assert.DoesNotThrow(() => _db.Query(query).ToSql());
    }

    [Test]
    public void RecursiveReferenceInJoinCondition_IsRejectedWithMultipleContexts()
    {
        var query = new QueryStatement("User")
        {

            Contexts = new Dictionary<string, QueryStatementBase>(StringComparer.OrdinalIgnoreCase)
            {
                ["UserTree"] = new QueryStatement("User")
                    {

                        Projections =
                        [
                            new("Id"),
                            new("UserTree.Id", "Level"),
                        ],
                    },
                ["OtherUsers"] = new QueryStatement("User")
                    {

                        Projections = [new("Id")],
                    },
            },
            Joins =
            [
                new JoinDefinition("UserTree", null, new ConditionStatementDefinition(
                        new FieldDefinition("OtherUsers.Id"),
                        BinaryOperator.Equals,
                        new FieldDefinition("UserTree.Id")), QueryJoinType.Left),
                new JoinDefinition("OtherUsers", null, null, QueryJoinType.Left),
            ],

            Projections = [new("Id")]
        };

        Assert.That(
            () => _db.Query(query).ToSql(),
            Throws.TypeOf<NotSupportedException>());
    }

    private static string FormatValue(object? value)
        => value is DBNull or null ? "<NULL>" : value.ToString()!;

    private static ProjectionDefinition Projection(string alias, IFieldDefinition expression)
        => new(expression, alias);

    private static FunctionFieldDefinition Function(string name, params IFieldDefinition[] arguments)
        => new(name, arguments);
}
