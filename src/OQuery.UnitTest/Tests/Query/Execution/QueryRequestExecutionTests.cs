using OQuery.QueryDefinitions.Parsers;

namespace OQuery.UnitTest.Tests.Query.Execution;

public sealed class QueryRequestExecutionTests : QueryTestBase
{
    public QueryRequestExecutionTests(DbTarget target) : base(target) { }

    [Test]
    public void DefinitionBuildsParameterizedSql()
    {
        var definition = new QueryStatement("User")
        {

            Projections = QueryDefinitionJsonParser.ParseProjection("Name, Manager.Name | ManagerName"),
            Filter = QueryDefinitionJsonParser.ParseFilter("Age > 18"),
            Sorts =
            [
                new SortDefinition(new FieldDefinition("Name"))
            ],
            Take = 10
        };

        var sql = _db.Query(definition).ToSql();

        Assert.That(sql.Parameters.Select(parameter => parameter.Value), Is.EqualTo(new object?[] { 18 }));
    }

    [Test]
    public void DefinitionExpandsNestedWildcardProjection()
    {
        var definition = new QueryStatement("User")
        {
            Projections = QueryDefinitionJsonParser.ParseProjection("Name, Manager.Manager.*"),
            Filter = QueryDefinitionJsonParser.ParseFilter("Name = 'Frank'"),
        };

        var records = _db.Query(definition).ToList();

        Assert.That(records, Has.Count.EqualTo(1));
        Assert.That(records[0]["Manager.Manager.Name"], Is.EqualTo("Bob"));
        Assert.That(records[0].Keys, Does.Contain("Manager.Manager.Id"));
    }

    [Test]
    public void DefinitionExecutesWithProjectionAndFilter()
    {
        var definition = new QueryStatement("User")
        {

            Projections = QueryDefinitionJsonParser.ParseProjection("Name"),
            Filter = QueryDefinitionJsonParser.ParseFilter("Name = 'Alice'"),
        };

        var records = _db.Query(definition).ToList();

        Assert.That(records, Has.Count.EqualTo(1));
        Assert.That(records[0]["Name"], Is.EqualTo("Alice"));
    }

    [Test]
    public void DefinitionFiltersOnFunctionExpression()
    {
        var definition = new QueryStatement("User")
        {

            Filter = new ConditionDefinition(
                LogicalOperator.And,
                new ConditionStatementDefinition(
                    null,
                    new FunctionFieldDefinition("Month", [new FieldDefinition("Birthday")]),
                    BinaryOperator.Equals,
                    new ConstFieldDefinition(3)))
        };

        var records = _db.Query(definition).ToList();

        Assert.That(records.Select(record => record["Name"]), Is.EqualTo(new object?[] { "Charlie" }));
    }

    [Test]
    public void DefinitionRejectsInvalidRangeAndEmptySetFilters()
    {
        var invalidRange = new QueryStatement("User")
        {

            Filter = new ConditionDefinition(
                LogicalOperator.And,
                new ConditionStatementDefinition(
                    LogicalOperator.And,
                    new FieldDefinition("Age"),
                    BinaryOperator.Between,
                    new GroupFieldDefintion([new ConstFieldDefinition(18)])))
        };
        var emptySet = new QueryStatement("User")
        {

            Filter = new ConditionDefinition(
                LogicalOperator.And,
                new ConditionStatementDefinition(
                    LogicalOperator.And,
                    new FieldDefinition("Name"),
                    BinaryOperator.In,
                    new GroupFieldDefintion([])))
        };

        Assert.Throws<FormatException>(() => _db.Query(invalidRange).ToSql());
        Assert.Throws<FormatException>(() => _db.Query(emptySet).ToSql());
    }

    [Test]
    public void RangeFilterAcceptsCommaSeparatedUiValue()
    {
        var definition = new QueryStatement("User")
        {

            Filter = new ConditionDefinition(
                LogicalOperator.And,
                new ConditionStatementDefinition(
                    LogicalOperator.And,
                    new FieldDefinition("Id"),
                    BinaryOperator.Between,
                    new ConstFieldDefinition("100,200"))
                {
                    Parameterized = true
                })
        };

        var sql = _db.Query(definition).ToSql();

        Assert.That(sql.Parameters.Select(parameter => parameter.Value), Is.EqualTo(new object?[] { "100", "200" }));
    }

    [Test]
    public void RangeFilterAcceptsCommaSeparatedValues()
    {
        var definition = QueryDefinitionJsonParser.ParseFilter("Id between <100,200>");

        var sql = _db.Query(new QueryStatement("User")
        {

            Filter = definition
        }).ToSql();

        Assert.That(sql.Parameters.Select(parameter => parameter.Value), Is.EqualTo(new object?[] { 100, 200 }));
    }

    [Test]
    public void DefinitionSupportsAggregateOnRootEntity()
    {
        var definition = new QueryStatement("User")
        {

            Projections = QueryDefinitionJsonParser.ParseProjection("Name, COUNT(Id) | InvoiceCount, SUM(Age) | Revenue, AVG(Age) | AverageOrderValue"),
            Filter = null
        };

        var records = _db.Query(definition).ToList();

        Assert.That(records, Is.Not.Empty);
        Assert.That(records[0]["InvoiceCount"], Is.EqualTo(1L));
    }

    [Test]
    public void DefinitionRejectsWildcardAndEmptyCountArguments()
    {
        var definition = new QueryStatement("User")
        {

            Projections = QueryDefinitionJsonParser.ParseProjection("Name, Count[*] | WildcardCount, Count[] | EmptyCount"),
            Filter = null
        };

        Assert.That(
            () => _db.Query(definition).ToSql(),
            Throws.TypeOf<UnauthorizedAccessException>()
                .With.Message.Contain("COUNT(*)"));
    }

    [Test]
    public void DefinitionSortsByCollectionAggregate()
    {
        var definition = new QueryStatement("User")
        {

            Projections = QueryDefinitionJsonParser.ParseProjection("Name, Sum(Members.Age) | TotalMemberAge"),
            Sorts = [new SortDefinition(new FunctionFieldDefinition("Sum", [new FieldDefinition("Members.Age")]))]
        };

        var records = _db.Query(definition).ToList();

        Assert.That(records.Select(record => record["Name"]),
            Is.EqualTo(new object?[] { "Charlie", "Eve", "Frank", "Bob", "David", "Alice" }));
    }

    [Test]
    public void DefinitionSortsByProjectedAlias()
    {
        var definition = new QueryStatement("User")
        {

            Projections = QueryDefinitionJsonParser.ParseProjection("Name, Count(Id) | TotalCount"),
            Sorts = [new SortDefinition(new FieldDefinition("TotalCount"), QuerySortDirection.Descending)]
        };

        var counts = _db.Query(definition).ToList()
            .Select(record => Convert.ToInt64(record["TotalCount"]))
            .ToList();

        Assert.That(counts, Is.Not.Empty);
        Assert.That(counts, Is.Ordered.Descending);
    }

    [Test]
    public void SortDefinitionParserSplitsTopLevelExpressionsAndSupportsDefaultDirection()
    {
        var sorts = QueryDefinitionJsonParser.ParseSorts("Sum(Age, <1>) DESC, Name");

        Assert.That(sorts, Has.Count.EqualTo(2));
        Assert.That(sorts[0].Field, Is.TypeOf<FunctionFieldDefinition>());
        Assert.That(sorts[0].Direction, Is.EqualTo(QuerySortDirection.Descending));
        Assert.That(((FieldDefinition)sorts[1].Field).FieldName, Is.EqualTo("Name"));
        Assert.That(sorts[1].Direction, Is.EqualTo(QuerySortDirection.Ascending));
    }

    [Test]
    public void DefinitionRejectsInvalidPaging()
    {
        var definition = new QueryStatement("User")
        {

            Take = -1
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => _db.Query(definition));
    }

    [Test]
    public void DefinitionJsonDeserializesRecursiveFilterValues()
    {
        const string json = """
            {
              "entity": "User",
              "filter": {
                "logicalOperation": 0,
                "filters": [{
                  "logicalOperator": 0,
                  "field": { "kind": "field", "field": "Name" },
                  "operation": 0,
                  "right": { "kind": "value", "value": "Alice" },
                  "parameterized": false
                }]
              }
            }
            """;

        var definition = System.Text.Json.JsonSerializer.Deserialize<QueryStatement>(
            json,
            QueryDefinitionJsonParser.CreateSerializerOptions())!;

        Assert.That(definition.Filter, Is.TypeOf<ConditionDefinition>());
        var filter = definition.Filter!.Filters.Single() as ConditionStatementDefinition;
        Assert.That(filter, Is.Not.Null);
        Assert.That(filter!.Left, Is.TypeOf<FieldDefinition>());
        Assert.That(((FieldDefinition)filter.Left).FieldName, Is.EqualTo("Name"));
        Assert.That(filter.Right, Is.TypeOf<ConstFieldDefinition>());
        Assert.That(((ConstFieldDefinition)filter.Right!).Value, Is.EqualTo("Alice"));

        var options = QueryDefinitionJsonParser.CreateSerializerOptions();
        var serialized = System.Text.Json.JsonSerializer.Serialize(definition, options);
        Assert.That(serialized, Does.Contain("\"left\":{\"kind\":\"field\",\"field\":\"Name\"}"));
        Assert.That(serialized, Does.Contain("\"right\":{\"kind\":\"value\",\"value\":\"Alice\"}"));
        var roundTrip = System.Text.Json.JsonSerializer.Deserialize<QueryStatement>(serialized, options)!;
        Assert.That(((FieldDefinition)((ConditionStatementDefinition)roundTrip.Filter!.Filters.Single()).Left).FieldName, Is.EqualTo("Name"));
    }

}
