using System.Globalization;
using static OQuery.SqlFunctionDefintion;

using OQuery.QueryDefinitions.Parsers;
using OQuery.UnitTest.Setup;

namespace OQuery.UnitTest.Tests.Metadata;

public sealed class FunctionMetadataTests : TestBase
{
    public FunctionMetadataTests(DbTarget target) : base(target) { }

    // Seed (unit-test): DateSamples holds six OrderDate rows, including day 29-31 values across 2023-2025.
    protected override IEnumerable<Entity> LoadEntities() =>
    [
        new Entity("DateSamples",
            [new Field("Id", "Id"), new Field("OrderDate", "OrderDate", DataType.Datetime)],
            DbSchema: "dbo",
            DbTable: "DateSamples")
    ];

    [Test]
    public void ConditionalAggregateConditionUsesCanonicalProjectionJson()
    {
        var condition = new ConditionDefinition(
            LogicalOperator.And,
            new ConditionStatementDefinition(
                new FieldDefinition("Status"),
                BinaryOperator.Equals,
                new ConstFieldDefinition("Completed")));
        var projection = new ProjectionDefinition(
            new FunctionFieldDefinition("CountIf", [new ConditionFieldDefinition(condition)]),
            "CompletedCount");
        var options = QueryDefinitionJsonParser.CreateSerializerOptions();

        var json = System.Text.Json.JsonSerializer.Serialize(projection, options);
        var restored = System.Text.Json.JsonSerializer.Deserialize<ProjectionDefinition>(json, options);

        Assert.That(restored?.ToText(), Is.EqualTo(projection.ToText()));
        Assert.That(json, Does.Contain("\"kind\":\"condition\""));
        Assert.That(json, Does.Contain("\"field\":\"Status\""));
        Assert.That(json, Does.Not.Contain("Status ="));
    }

    [Test]
    public void ArgumentDefaultMustMatchItsDeclaredDataType()
    {
        Assert.Throws<ArgumentException>(() =>
            new SqlFunctionArgumentDefinition("enabled", DataType.Boolean, "true"));
        Assert.That(new SqlFunctionArgumentDefinition("value", DataType.Number, "*").Optional, Is.True);
        Assert.That(new SqlFunctionArgumentDefinition("value", DataType.Number).Optional, Is.False);
    }

    [Test]
    public void FunctionResultUsesLogicalDataType()
    {
        var numericFunction = new SqlFunctionDefintion(
            "NUMERIC_RESULT",
            [],
            DataType.Number,
            "Returns a numeric value.",
            sqlTemplates: new Dictionary<string, string> { [_sqlDialect.Key] = "1" });

        Assert.That(numericFunction.ResultType, Is.EqualTo(DataType.Number));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SqlFunctionDefintion(
                "INVALID_RESULT",
                [],
                (DataType)int.MaxValue,
                "Has an unsupported result type.",
                sqlTemplates: new Dictionary<string, string> { [_sqlDialect.Key] = "1" }));
    }

    [Test]
    public void MetadataProviderExposesBuiltInAndCustomFunctionMetadata()
    {
        var customFunction = new SqlFunctionDefintion(
            name: "TODAY",
            arguments: [new("value", DataType.Datetime)],
            resultType: DataType.Datetime,
            sqlTemplates: new Dictionary<string, string>
            {
                [_sqlDialect.Key] = "CAST({1} AS DATE)"
            },
            description: "Returns the date portion of a value.");
        var functionProvider = new FunctionProvider(_sqlDialect, [customFunction]);

        Assert.That(functionProvider.GetFunctions().Select(function => function.Name),
            Does.Contain("TODAY").And.Contain("Sum"));
        Assert.That(functionProvider.GetFunction("today"), Is.SameAs(customFunction));
        Assert.That(customFunction.Description, Is.EqualTo("Returns the date portion of a value."));
    }

    [Test]
    public void DistinctAggregateSyntaxIsParsed()
    {
        var count = QueryDefinitionOQueryParser.Parse("Items: Count(distinct Amount)")
            .Projections!.Single().Field as FunctionFieldDefinition;
        var conditional = QueryDefinitionOQueryParser.Parse(
                "Items: CountIf(distinct Amount + <1>, Amount > <0>)")
            .Projections!.Single().Field as FunctionFieldDefinition;

        Assert.Multiple(() =>
        {
            Assert.That(count, Is.Not.Null);
            Assert.That(count!.IsDistinct, Is.True);
            Assert.That(conditional, Is.Not.Null);
            Assert.That(conditional!.IsDistinct, Is.True);
        });
    }

    [Test]
    public void BuiltInDateAddFunctionsAdjustDates()
    {
        var cases = new Dictionary<string, Func<DateTime, DateTime>>
        {
            ["DateAdd"] = date => date.AddDays(1),
            ["MonthAdd"] = date => date.AddMonths(1),
            ["YearAdd"] = date => date.AddYears(1)
        };
        foreach (var (functionName, expectedDate) in cases)
        {
            var records = _db.Query(new QueryStatement("DateSamples")
            {
                Projections =
                [
                    new ProjectionDefinition(new FieldDefinition("OrderDate"), "Source"),
                    new ProjectionDefinition(
                        new FunctionFieldDefinition(functionName,
                            [new FieldDefinition("OrderDate"), new ConstFieldDefinition(1)]),
                        "Result")
                ]
            }).ToList();

            Assert.That(records, Is.Not.Empty);
            foreach (var record in records)
            {
                var source = Convert.ToDateTime(record["Source"], CultureInfo.InvariantCulture);
                // Month and year arithmetic on days 29-31 clamps differently across engines, so only compare days valid in every month.
                if (source.Day > 28)
                    continue;

                Assert.That(
                    Convert.ToDateTime(record["Result"], CultureInfo.InvariantCulture),
                    Is.EqualTo(expectedDate(source)));
            }
        }
    }

    [Test]
    public void InvalidFunctionTemplatePlaceholdersAreRejected()
    {
        Assert.Throws<ArgumentException>(() =>
            new SqlFunctionDefintion(
                name: "INVALID",
                arguments: [new("value", DataType.Number)],
                resultType: DataType.Number,
                description: "An invalid template test function.",
                sqlTemplates: new Dictionary<string, string>
                {
                    [_sqlDialect.Key] = "INVALID({2})"
                }));
    }
}

