using OQuery.QueryDefinitions.Parsers;

namespace OQuery.UnitTest.Tests.Insert.Parser;

[TestFixture]
internal sealed class InsertParserTests
{
    [Test]
    public void ParseInsert_SplitsRowsAtTopLevelCommasAndUnescapesQuotes()
    {
        var statement = QueryDefinitionOQueryParser.ParseInsert("""
            User: Manager.Name, Name, Age
              Insert
                'Eve', 'Tom, ''Smith''', null
            """);

        Assert.Multiple(() =>
        {
            Assert.That(statement.Entity, Is.EqualTo("User"));
            Assert.That(statement.Fields, Is.EqualTo(new[] { "Manager.Name", "Name", "Age" }));
            Assert.That(statement.Values.Single(), Is.EqualTo(new object[] { "Eve", "Tom, 'Smith'", null! }));
        });
    }

    [Test]
    public void ParseInsert_RejectsRowWithWrongValueCount()
    {
        var ex = Assert.Throws<FormatException>(() => QueryDefinitionOQueryParser.ParseInsert("""
            User: Name, Age
              Insert
                'Ann'
            """));

        Assert.That(ex!.Message, Does.Contain("has 1 values, but the header lists 2 fields"));
    }

    [Test]
    public void ParseInsert_RejectsWhereWithInsert()
    {
        Assert.Throws<FormatException>(() => QueryDefinitionOQueryParser.ParseInsert("""
            User: Name
              Where Age > <1>
              Insert
                'Ann'
            """));
    }
}
