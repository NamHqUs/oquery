using OQuery.QueryDefinitions.Parsers;

namespace OQuery.UnitTest.Tests.Query.Execution;

internal sealed class QueryDefinitionDatabaseTests : QueryTestBase
{
    public QueryDefinitionDatabaseTests(DbTarget target) : base(target) { }


    [Test]
    public void OperatorFieldsRespectArithmeticPrecedence()
    {
        var query = new QueryStatement("User")
        {

            Projections =
            [
                new ProjectionDefinition(
                    new GroupFieldDefintion(
                        QueryDefinitionJsonParser.ParseExpression("<1> + <2> * <3> - <3>")),
                    "Calculated")
            ]
        };

        var result = _db.Query(query).ToList();

        Assert.That(result[0]["Calculated"], Is.EqualTo(4m));
    }
}
