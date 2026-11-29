using Microsoft.Data.Sqlite;
﻿using Microsoft.Data.SqlClient;
using OQuery.Operations.Modify;

namespace OQuery.UnitTest.Update;

[TestFixture]
public sealed class UpdateTest
{
    [Test]
    public void SqlServerUpdateRendersSetAndKeyMatchForRootField()
    {
        using var connection = new SqlConnection();
        using var db = new OQueryEngine(connection, CreateMetadata(), new SqlServerDialect());

        var sql = db.Query("Sellers")
            .Where(seller => seller["Id"] == 1)
            .ToUpdateSql(new Dictionary<string, object?> { ["Name"] = "Updated Name" });

        Assert.That(sql, Does.StartWith("UPDATE [dbo].[Sellers]"));
        Assert.That(sql, Does.Contain("SET [Name] = @p"));
        Assert.That(sql, Does.Contain("WHERE EXISTS (SELECT 1 FROM ("));
    }

    [Test]
    public void UpdateChangesOnlyRowsSelectedByWhere()
    {
        using var connection = OpenSeededConnection();
        using var db = new OQueryEngine(connection, CreateMetadata(), new SqliteDialect());

        var affected = db.Query("Sellers")
            .Where(seller => seller["Id"] == 1)
            .Update(new Dictionary<string, object?> { ["Name"] = "Ann Updated" });

        Assert.That(affected, Is.EqualTo(1));
        Assert.That(ReadScalars<string>(connection, "SELECT Name FROM Sellers ORDER BY Id"),
            Is.EqualTo(new[] { "Ann Updated", "Ben", "Cy" }));
    }

    [Test]
    public void RelationPathUpdateTargetsChildRowsOfMatchingParents()
    {
        using var connection = OpenSeededConnection();
        using var db = new OQueryEngine(connection, CreateMetadata(), new SqliteDialect());

        var query = db.Query("Sellers").Where(seller => seller["Department.Name"] == "HR");
        var values = new Dictionary<string, object?> { ["Members.Salary"] = 999 };

        var ex = Assert.Throws<MultiRowUpdateConfirmationRequiredException>(() => query.Update(values));
        Assert.That(ex!.RowCount, Is.EqualTo(3));
        Assert.That(ReadScalars<int>(connection, "SELECT Salary FROM Members ORDER BY Id"),
            Is.EqualTo(new[] { 100, 200, 300, 400 }));

        Assert.That(query.Update(values, confirmMultipleRows: true), Is.EqualTo(3));
        Assert.That(ReadScalars<int>(connection, "SELECT Salary FROM Members ORDER BY Id"),
            Is.EqualTo(new[] { 999, 999, 999, 400 }));
    }

    [Test]
    public void SingleRelationRowUpdateDoesNotRequireConfirmation()
    {
        using var connection = OpenSeededConnection();
        using var db = new OQueryEngine(connection, CreateMetadata(), new SqliteDialect());

        var affected = db.Query("Sellers")
            .Where(seller => seller["Id"] == 3)
            .Update(new Dictionary<string, object?> { ["Members.Salary"] = 500 });

        Assert.That(affected, Is.EqualTo(1));
        Assert.That(ReadScalars<int>(connection, "SELECT Salary FROM Members ORDER BY Id"),
            Is.EqualTo(new[] { 100, 200, 300, 500 }));
    }

    [Test]
    public void UpdateWithoutWhereIsRejected()
    {
        using var connection = OpenSeededConnection();
        using var db = new OQueryEngine(connection, CreateMetadata(), new SqliteDialect());

        Assert.That(
            () => db.Query("Sellers").Update(new Dictionary<string, object?> { ["Name"] = "X" }),
            Throws.InvalidOperationException.With.Message.Contains("requires a Where clause"));
        Assert.That(ReadScalars<string>(connection, "SELECT Name FROM Sellers ORDER BY Id"),
            Is.EqualTo(new[] { "Ann", "Ben", "Cy" }));
    }

    [Test]
    public void OQueryUpdateClauseChangesRowsSelectedByWhere()
    {
        using var connection = OpenSeededConnection();
        using var db = new OQueryEngine(connection, CreateMetadata(), new SqliteDialect());

        var affected = db.UpdateOqr("""
            Sellers:
            Where Department.Name = <HR>
            Update
              Members.Salary = 999
            """, confirmMultipleRows: true);

        Assert.That(affected, Is.EqualTo(3));
        Assert.That(ReadScalars<int>(connection, "SELECT Salary FROM Members ORDER BY Id"),
            Is.EqualTo(new[] { 999, 999, 999, 400 }));
    }

    [Test]
    public void OQueryUpdateRejectsUnquotedTextValues()
    {
        using var connection = OpenSeededConnection();
        using var db = new OQueryEngine(connection, CreateMetadata(), new SqliteDialect());

        Assert.That(
            () => db.UpdateOqr("""
                Sellers:
                Where Id = 1
                Update
                  Name = Ann
                """),
            Throws.TypeOf<FormatException>().With.Message.Contains("angle brackets"));
    }

    private static MetadataProvider CreateMetadata()
        => new(
        [
            new Entity("Sellers",
                [new Field("Id", "Id"), new Field("Name", "Name"), new Field("DepartmentId", "DepartmentId")],
                DbTable: "Sellers",
                Relations:
                [
                    new Relation("Department", "Departments", RelationType.Lookup, [new RelationItem("DepartmentId", "Id")]),
                    new Relation("Members", "Members", RelationType.Collection, [new RelationItem("Id", "SellerId")])
                ]),
            new Entity("Departments",
                [new Field("Id", "Id"), new Field("Name", "Name")],
                DbTable: "Departments"),
            new Entity("Members",
                [new Field("Id", "Id"), new Field("SellerId", "SellerId"), new Field("Salary", "Salary")],
                DbTable: "Members")
        ]);

    private static SqliteConnection OpenSeededConnection()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE Departments (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL);
            CREATE TABLE Sellers (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, DepartmentId INTEGER NOT NULL);
            CREATE TABLE Members (Id INTEGER PRIMARY KEY, SellerId INTEGER NOT NULL, Salary INTEGER NOT NULL);
            INSERT INTO Departments (Id, Name) VALUES (1, 'HR'), (2, 'IT');
            INSERT INTO Sellers (Id, Name, DepartmentId) VALUES (1, 'Ann', 1), (2, 'Ben', 1), (3, 'Cy', 2);
            INSERT INTO Members (Id, SellerId, Salary) VALUES (10, 1, 100), (11, 1, 200), (12, 2, 300), (13, 3, 400);
            """;
        command.ExecuteNonQuery();
        return connection;
    }

    private static List<T> ReadScalars<T>(SqliteConnection connection, string sql)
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
