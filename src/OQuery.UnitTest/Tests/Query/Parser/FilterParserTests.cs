using OQuery.QueryDefinitions.Parsers;

namespace OQuery.UnitTest.Tests.Query.Parser;

internal sealed class FilterParserTests : QueryTestBase
{
    public FilterParserTests(DbTarget target) : base(target) { }


    [Test]
    public void Filter_FromText()
    {
        var query = new QueryStatement("User")
        {

            Projections = QueryDefinitionJsonParser.ParseProjection("Name | Name, Age | Age, Birthday | Birthday"),
            Filter = QueryDefinitionJsonParser.ParseFilter("Name <> <Draft> And Age > <20>"),
        };

        var queryText = QueryDefinitionOQueryParser.Write(query);
        Assert.That(queryText, Does.Contain("Where Name <> <Draft> AND Age > <20>"));

        var data = _db.Query(query).ToList();
        Assert.That(data.Count, Is.GreaterThan(0));
    }

    [Test]
    public void Filter_AllowsParenthesizedExpressionAsValue()
    {
        var filter = QueryDefinitionJsonParser.ParseFilter("Total = (Minimum + <1>)");

        Assert.That(filter!.ToText(), Is.EqualTo("Total = Minimum + <1>"));
    }

    [Test]
    public void Filter_ParsesExistsAndNotExistsContextConditions()
    {
        var filter = QueryDefinitionJsonParser.ParseFilter(
            "(Any(Members, Name = <Bob>)) AND NotAny(Members, Name = <David>)");

        Assert.That(
            filter!.ToText(),
            Is.EqualTo("Any(Members, Name = <Bob>) AND NotAny(Members, Name = <David>)"));
    }

    [Test]
    public void Filter_FromOQueryText_SupportsIsNotNull()
    {
        var query = QueryDefinitionOQueryParser.Parse("""
            User: Name
              Where ManagerId Is Not Null
            """);

        var filter = query.Filter!.Filters.Single();
        var statement = (ConditionStatementDefinition)filter;

        Assert.Multiple(() =>
        {
            Assert.That(statement.Operator, Is.EqualTo(BinaryOperator.IsNotNull));
            Assert.That(statement.Right, Is.Null);
        });
    }

    [Test]
    public void Delete_FromOQueryText_AcceptsClausesOnHeaderLine()
    {
        var statement = QueryDefinitionOQueryParser.ParseDelete("Departments: Where Id = <1> Delete Cascade");

        Assert.Multiple(() =>
        {
            Assert.That(statement.Entity, Is.EqualTo("Departments"));
            Assert.That(statement.Cascade, Is.True);
            Assert.That(statement.Confirm, Is.False);
            Assert.That(statement.Filter!.ToText(), Is.EqualTo("Id = <1>"));
        });
    }

    [Test]
    public void Delete_FromOQueryText_KeepsKeywordsInsideQuotesOnHeaderLine()
    {
        var statement = QueryDefinitionOQueryParser.ParseDelete("Users: Where Name = 'Draft delete' Delete Confirm");

        Assert.Multiple(() =>
        {
            Assert.That(statement.Filter!.ToText(), Does.Contain("Draft delete"));
            Assert.That(statement.Confirm, Is.True);
        });
    }

    [Test]
    public void Filter_ParsesDottedCollectionAnyAndNotAny()
    {
        var any = QueryDefinitionJsonParser.ParseFilter("Members.Any(Salary > <80000>)");
        var notAny = QueryDefinitionJsonParser.ParseFilter("Members.NotAny()");

        Assert.Multiple(() =>
        {
            Assert.That(any!.Filters.Single(), Is.TypeOf<FunctionCondition>());
            Assert.That(((FunctionCondition)any.Filters.Single()).Function.FunctionName, Is.EqualTo("Any"));
            Assert.That(((FunctionCondition)notAny!.Filters.Single()).Function.FunctionName, Is.EqualTo("NotAny"));
        });
    }

    [Test]
    public void Filter_CollectionPredicateJson_UsesFunctionShapeAndMatchesTextForm()
    {
        const string json = """
            {
              "kind": "function",
              "function": "Members.NotAny",
              "arguments": [{ "kind": "field", "field": "Name = <Bob>" }]
            }
            """;

        var condition = System.Text.Json.JsonSerializer.Deserialize<IConditionDefintion>(
            json,
            QueryDefinitionJsonParser.CreateSerializerOptions());
        var fromText = QueryDefinitionJsonParser.ParseFilter("Members.NotAny(Name = <Bob>)");

        Assert.Multiple(() =>
        {
            Assert.That(
                ((FunctionCondition)condition!).Function.ToText(),
                Is.EqualTo(((FunctionCondition)fromText!.Filters.Single()).Function.ToText()));
            Assert.That(
                System.Text.Json.JsonSerializer.Serialize(condition, QueryDefinitionJsonParser.CreateSerializerOptions()),
                Does.Contain("\"function\":\"NotAny\""));
        });
    }

    [Test]
    public void Filter_CollectionPredicateFollowedByAnd_ParsesAsSeparateCondition()
    {
        var filter = QueryDefinitionJsonParser.ParseFilter("Members.Any(Name = <Bob>) And Age > <1>");

        Assert.Multiple(() =>
        {
            Assert.That(filter!.Filters, Has.Count.EqualTo(2));
            Assert.That(filter.Filters[0], Is.TypeOf<FunctionCondition>());
            Assert.That(filter.Filters[1], Is.TypeOf<ConditionStatementDefinition>());
        });
    }
}
