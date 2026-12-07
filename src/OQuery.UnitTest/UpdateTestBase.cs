using System.Data;

namespace OQuery.UnitTest;

// Update tests own their Sellers, Departments, Managers and Members tables and reseed them before every test.
public abstract class UpdateTestBase(DbTarget target) : TestBase(target)
{
    private sealed record SeedTable(string Name, (string Column, string Type)[] Columns, object?[][] Rows);

    private static readonly SeedTable[] SeedTables =
    [
        new("Departments",
            [("Id", "INT NOT NULL PRIMARY KEY"), ("Name", "VARCHAR(50) NOT NULL")],
            [[1, "HR"], [2, "IT"]]),
        new("Managers",
            [("Id", "INT NOT NULL PRIMARY KEY"), ("Name", "VARCHAR(50) NOT NULL"), ("Age", "INT NOT NULL")],
            [[1, "Mia", 40], [2, "Noah", 50]]),
        new("Sellers",
            [("Id", "INT NOT NULL PRIMARY KEY"), ("Name", "VARCHAR(50) NOT NULL"), ("DepartmentId", "INT NOT NULL"), ("ManagerId", "INT NOT NULL")],
            [[1, "Ann", 1, 1], [2, "Ben", 1, 1], [3, "Cy", 2, 2]]),
        new("Members",
            [("Id", "INT NOT NULL PRIMARY KEY"), ("SellerId", "INT NOT NULL"), ("Salary", "INT NOT NULL")],
            [[10, 1, 100], [11, 1, 200], [12, 2, 300], [13, 3, 400]]),
        new("Staff",
            [("Id", "INT NOT NULL PRIMARY KEY"), ("ManagerId", "INT NULL")],
            [[1, null], [2, 1], [3, 2], [4, 1]])
    ];

    private static readonly Entity[] UpdateEntities =
    [
        new Entity("Sellers",
            [new Field("Id", "Id"), new Field("Name", "Name"), new Field("DepartmentId", "DepartmentId"), new Field("ManagerId", "ManagerId")],
            DbTable: "Sellers",
            Relations:
            [
                new Relation("Department", "Departments", RelationType.Lookup, [new RelationItem("DepartmentId", "Id")]),
                new Relation("Manager", "Managers", RelationType.Lookup, [new RelationItem("ManagerId", "Id")]),
                new Relation("Mentor", "Sellers", RelationType.Lookup, [new RelationItem("ManagerId", "Id")]),
                new Relation("Members", "Members", RelationType.Collection, [new RelationItem("Id", "SellerId")])
            ]),
        new Entity("Departments",
            [new Field("Id", "Id"), new Field("Name", "Name")],
            DbTable: "Departments"),
        new Entity("Managers",
            [new Field("Id", "Id"), new Field("Name", "Name"), new Field("Age", "Age")],
            DbTable: "Managers"),
        new Entity("Members",
            [new Field("Id", "Id"), new Field("SellerId", "SellerId"), new Field("Salary", "Salary")],
            DbTable: "Members"),
        new Entity("Staff",
            [new Field("Id", "Id"), new Field("ManagerId", "ManagerId")],
            DbTable: "Staff",
            Relations:
            [
                new Relation("Reports", "Staff", RelationType.Collection, [new RelationItem("Id", "ManagerId")])
            ])
    ];

    protected override IEnumerable<Entity> LoadEntities() => UpdateEntities;

    protected override void ResetDatabase()
    {
        foreach (var table in SeedTables)
        {
            var physicalName = _sqlDialect.RenderTable(UpdateEntities.Single(entity => entity.Name == table.Name));
            TryExecute($"DROP TABLE {physicalName}");
            Execute($"CREATE TABLE {physicalName} ({string.Join(", ", table.Columns.Select(column => $"{_sqlDialect.QuoteIdentifier(column.Column)} {column.Type}"))})");

            var columns = string.Join(", ", table.Columns.Select(column => _sqlDialect.QuoteIdentifier(column.Column)));
            foreach (var row in table.Rows)
            {
                var values = string.Join(", ", row.Select(_sqlDialect.FormatParameterValue));
                Execute($"INSERT INTO {physicalName} ({columns}) VALUES ({values})");
            }
        }
    }

    private void Execute(string sql)
    {
        using var command = Connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    // The table may not exist yet on a fresh database, and portable SQL has no DROP TABLE IF EXISTS.
    private void TryExecute(string sql)
    {
        try
        {
            Execute(sql);
        }
        catch (Exception)
        {
        }
    }

    protected static List<T> ReadScalars<T>(IDbConnection connection, string sql)
        where T : notnull
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var values = new List<T>();
        while (reader.Read())
            values.Add((T)Convert.ChangeType(reader.GetValue(0), typeof(T)));
        return values;
    }
}
