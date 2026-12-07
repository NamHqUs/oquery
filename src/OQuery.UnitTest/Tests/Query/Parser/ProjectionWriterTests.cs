using OQuery.QueryDefinitions.Parsers;

namespace OQuery.UnitTest.Tests.Query.Parser;

[TestFixture]
public sealed class ProjectionWriterTests
{
    [Test]
    public void Write_WrapsLongProjectionIntoLinesWithinLimit_AndRoundTrips()
    {
        var names = Enumerable.Range(1, 20).Select(index => $"ProjectionColumn{index:00}").ToArray();
        var query = new QueryStatement("User")
        {
            Projections = QueryDefinitionJsonParser.ParseProjection(string.Join(", ", names)),
        };

        var text = QueryDefinitionOQueryParser.Write(query);
        var lines = text.Split(Environment.NewLine);

        Assert.Multiple(() =>
        {
            Assert.That(lines.Length, Is.GreaterThan(2));
            Assert.That(lines, Has.All.Length.LessThanOrEqualTo(120));
            Assert.That(lines[0], Does.StartWith("User: ProjectionColumn01, ProjectionColumn02"));
            Assert.That(lines.Skip(1), Has.All.StartWith("    ProjectionColumn"));
        });
        Assert.That(QueryDefinitionOQueryParser.Parse(text).Projections!.Select(projection => projection.ToText()), Is.EqualTo(names));
    }

    [Test]
    public void Write_BreaksBeforeNewRelationAndCustomField_AsSpecified()
    {
        var query = QueryDefinitionOQueryParser.Parse(
            "Products: Id, Name, Category, UnitPrice, CostPrice, Items.Quantity, Items.UnitPrice, Items.Count(distinct OrderId) TotalOrder");

        var text = QueryDefinitionOQueryParser.Write(query);

        Assert.That(text, Is.EqualTo(string.Join(Environment.NewLine,
            "Products: Id, Name, Category, UnitPrice, CostPrice, ",
            "    Items.Quantity, Items.UnitPrice, ",
            "    Items.Count(distinct OrderId) TotalOrder")));
    }

    [Test]
    public void ToText_WritesEachSelectStageAsOQueryTextAndRoundTrips()
    {
        var query = QueryDefinitionOQueryParser.Parse("Sellers: Id SellerId\n  Where SellerId > <1>\n  Select SellerId\n  Take 3");

        Assert.Multiple(() =>
        {
            Assert.That(query.ToText(), Is.EqualTo(string.Join(Environment.NewLine,
                "Sellers: Id SellerId",
                "  Where SellerId > <1>",
                "  Select SellerId",
                "  Take 3")));
            Assert.That(QueryDefinitionOQueryParser.Parse(query.ToText()).ToText(), Is.EqualTo(query.ToText()));
        });
    }

    [Test]
    public void ToText_WritesSelectAllFirstStageAsStarBeforeLaterStages()
    {
        var query = new QueryStatement("Sellers")
        {
            Stages = [new QueryStageStatement { Projections = QueryDefinitionJsonParser.ParseProjection("Id") }],
        };

        var text = query.ToText();

        Assert.Multiple(() =>
        {
            Assert.That(text, Is.EqualTo(string.Join(Environment.NewLine, "Sellers: *", "  Select Id")));
            Assert.That(QueryDefinitionOQueryParser.Parse(text).Stages, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Write_KeepsShortProjectionOnOneLine()
    {
        var query = new QueryStatement("User")
        {
            Projections = QueryDefinitionJsonParser.ParseProjection("Id, Name"),
        };

        Assert.That(QueryDefinitionOQueryParser.Write(query), Is.EqualTo("User: Id, Name"));
    }
}
