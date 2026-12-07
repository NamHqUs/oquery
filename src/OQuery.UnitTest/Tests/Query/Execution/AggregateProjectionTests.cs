using OQuery.QueryDefinitions.Parsers;

namespace OQuery.UnitTest.Tests.Query.Execution;

public sealed class AggregateProjectionTests : QueryTestBase
{
    public AggregateProjectionTests(DbTarget target) : base(target) { }

    [Test]
    public void ParenthesizedArithmeticWhereFiltersRowsByComputedValue()
    {
        var query = QueryDefinitionOQueryParser.Parse("""
            User: Id, Members.Count() a
              Where (a + 1) * 2 > <5>
            """);
        var expected = _db.Query(QueryDefinitionOQueryParser.Parse("User: Id, Members.Count() a"))
            .ToList()
            .Where(row => (Convert.ToInt64(row["a"] ?? 0) + 1) * 2 > 5)
            .Select(row => Convert.ToInt64(row["Id"]))
            .Order()
            .ToList();

        var actual = _db.Query(query)
            .ToList()
            .Select(row => Convert.ToInt64(row["Id"]))
            .Order()
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(expected, Is.Not.Empty);
            Assert.That(actual, Is.EqualTo(expected));
        });
    }

    [Test]
    public void StagedAggregateAndExpressionsFilterOnEarlierAliases()
    {
        var query = QueryDefinitionOQueryParser.Parse("""
            User: *, Members.Count() a, a + 1 b
              Where a + 1 > 1
              Select *, b + 2 c
              Where c + b*2 > 1
            """);
        var counts = _db.Query(QueryDefinitionOQueryParser.Parse("User: Id, Members.Count() a")).ToList();
        var expected = counts
            .Where(row => Convert.ToInt64(row["a"] ?? 0) + 1 > 1)
            .Select(row => (Id: Convert.ToInt64(row["Id"]), C: Convert.ToInt64(row["a"] ?? 0) + 3))
            .OrderBy(row => row.Id)
            .ToList();

        var actual = _db.Query(query)
            .ToList()
            .Select(row => (Id: Convert.ToInt64(row["Id"]), C: Convert.ToInt64(row["c"])))
            .OrderBy(row => row.Id)
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(expected, Is.Not.Empty);
            Assert.That(actual, Is.EqualTo(expected));
        });
    }

    [Test]
    public void RootAggregateWithStagedSelect_WhereAfterTake_FiltersTakenRows()
    {
        var query = QueryDefinitionOQueryParser.Parse("""
            User: *, Count()
              OrderBy Name Desc
              Take 2
              Where ManagerId is not null
              Select Name
            """);
        var expectedNames = _db.Query(QueryDefinitionOQueryParser.Parse("User: Id, Name, ManagerId"))
            .ToList()
            .OrderByDescending(row => (string)row["Name"]!, StringComparer.Ordinal)
            .Take(2)
            .Where(row => row["ManagerId"] is not null)
            .Select(row => (string)row["Name"]!)
            .ToList();

        var rows = _db.Query(query).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(expectedNames, Is.Not.Empty);
            Assert.That(rows.Select(row => row["Name"]).ToList(), Is.EqualTo(expectedNames));
            Assert.That(rows.All(row => row.Count == 1 && row.ContainsKey("Name")), Is.True);
        });
    }

    [Test]
    public void CollectionField_Projection_Sum()
    {
        var query = _db.Query("User").Select("Name", "Members.Sum(Age)");
        var data = query.ToList();

        var actualValues = data.ToDictionary(
            e => (string)e["Name"]!,
            e => Convert.ToInt32(e["Members.Sum(Age)"] ?? 0));

        Assert.That(actualValues, Is.EqualTo(new Dictionary<string, int>
        {
            ["Alice"] = 59,
            ["Bob"] = 35,
            ["Charlie"] = 0,
            ["David"] = 49,
            ["Eve"] = 0,
            ["Frank"] = 0,
        }));
    }

    [Test]
    public void CollectionField_Projection_Sum_Nested()
    {
        var query = _db.Query("User").Select("Name", "Members.Sum(Age)", "Members.Members.Sum(Age)");
        var data = query.ToList();

        Assert.That(data, Is.Not.Empty);
        Assert.That(data.All(record => record.ContainsKey("Members.Members.Sum(Age)")), Is.True);
    }

    [Test]
    public void CollectionField_Projection_MultiHopPath_MatchesEquivalentArgumentPath()
    {
        var data = _db.Query("User")
            .Select("Name", "Members.Members.Sum(Age)", "Members.Sum(Members.Age)")
            .ToList();

        Assert.That(data, Is.Not.Empty);
        Assert.That(
            data.All(record => Equals(record["Members.Members.Sum(Age)"], record["Members.Sum(Members.Age)"])),
            Is.True);
    }

    [Test]
    public void CollectionField_Projection_RootAggregate_BareNameBelongsToRootContext()
    {
        var data = _db.Query("User")
            .Select("Name", "Age", "Sum(Members.Age * Age)", "Members.Sum(Age)")
            .ToList()
            .Where(record => record["Members.Sum(Age)"] is not null)
            .ToList();

        Assert.That(data, Is.Not.Empty);
        Assert.That(
            data.All(record => Convert.ToDecimal(record["Sum(Members.Age * Age)"]) ==
                Convert.ToDecimal(record["Age"]) * Convert.ToDecimal(record["Members.Sum(Age)"])),
            Is.True);
    }

    [Test]
    public void CollectionField_Pipeline_CountEqualsExplicitCountOver()
    {
        var data = _db.Query("User")
            .Select("Name", "Members.Count()", "CountOver(Members)")
            .ToList();

        Assert.That(data, Is.Not.Empty);
        Assert.That(
            data.All(record => Equals(record["Members.Count()"], record["CountOver(Members)"])),
            Is.True);
    }

    [Test]
    public void CollectionField_Projection_NestedAverage_EqualsSumOverCount()
    {
        var data = _db.Query("User")
            .Select("Name", "Members.Members.Avg(Age)", "Members.Members.Sum(Age)", "Members.Members.Count(Id)")
            .ToList()
            .Where(record => record["Members.Members.Count(Id)"] is not null && Convert.ToDecimal(record["Members.Members.Count(Id)"]) > 0)
            .ToList();

        Assert.That(data, Is.Not.Empty);
        Assert.That(
            data.All(record => Math.Abs(
                Convert.ToDecimal(record["Members.Members.Avg(Age)"]) -
                Convert.ToDecimal(record["Members.Members.Sum(Age)"]) / Convert.ToDecimal(record["Members.Members.Count(Id)"])) < 0.000001m),
            Is.True);
    }

    [Test]
    public void RootAverageOfIntegerFieldKeepsFractionalPart()
    {
        var rows = _db.QueryOqr("""
            User:
                Avg(Age) Average
            """).ToList();

        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.That(Convert.ToDouble(rows[0]["Average"]), Is.EqualTo(188d / 6).Within(0.000001));
    }

    [Test]
    public void CollectionField_Projection_ArgumentPath_DoesNotMultiplyPlainAggregate()
    {
        var plain = _db.Query("User").Select("Name", "Members.Count(Id)").ToList()
            .ToDictionary(record => (string)record["Name"]!, record => record["Members.Count(Id)"]);

        var mixed = _db.Query("User").Select("Name", "Members.Count(Id)", "Members.Count(Members.Id)").ToList();

        Assert.That(mixed.ToDictionary(record => (string)record["Name"]!, record => record["Members.Count(Id)"]),
            Is.EqualTo(plain));
    }

    [Test]
    public void CollectionField_Projection_RootAggregateOverCollectionPath_EqualsReceiverForm()
    {
        var data = _db.Query("User")
            .Select("Name", "Count(Members.Id)", "Members.Count(Id)")
            .ToList();

        Assert.That(data, Is.Not.Empty);
        Assert.That(
            data.All(record => Equals(record["Count(Members.Id)"], record["Members.Count(Id)"])),
            Is.True);
    }

    [Test]
    public void CollectionField_Projection_Count()
    {
        var query = _db.Query("User").Select("Name", "Members.Count(Id)");
        var data = query.ToList();

        var actualValues = data.ToDictionary(
            e => (string)e["Name"]!,
            e => Convert.ToInt32(e["Members.Count(Id)"]));

        Assert.That(actualValues, Is.EqualTo(new Dictionary<string, int>
        {
            ["Alice"] = 2,
            ["Bob"] = 1,
            ["Charlie"] = 0,
            ["David"] = 2,
            ["Eve"] = 0,
            ["Frank"] = 0,
        }));
    }

    [Test]
    public void CollectionField_Projection_CountWithoutAnArgument()
    {
        var query = _db.Query("User").Select("Name", "Members.Count()");
        var data = query.ToList();

        var actualValues = data.ToDictionary(
            e => (string)e["Name"]!,
            e => Convert.ToInt32(e["Members.Count()"]));

        Assert.That(actualValues, Is.EqualTo(new Dictionary<string, int>
        {
            ["Alice"] = 2,
            ["Bob"] = 1,
            ["Charlie"] = 0,
            ["David"] = 2,
            ["Eve"] = 0,
            ["Frank"] = 0,
        }));
    }

    [Test]
    public void CollectionField_Projection_CountIf()
    {
        var query = _db.Query("User")
            .Select(
                "Id",
                "Name",
                "Members.Name",
                "Members.CountIf(Name like <Bob>)",
                "Members.CountIf(Name like <David>)");
        var data = query.ToList();

        var actualValues = data
            .GroupBy(record => (string)record["Name"]!)
            .ToDictionary(
                group => group.Key,
                group => (
                    Bob: Convert.ToInt32(group.First()["Members.CountIf(Name like <Bob>)"]),
                    David: Convert.ToInt32(group.First()["Members.CountIf(Name like <David>)"])));

        Assert.That(actualValues, Is.EqualTo(new Dictionary<string, (int Bob, int David)>
        {
            ["Alice"] = (1, 0),
            ["Bob"] = (0, 1),
            ["Charlie"] = (0, 0),
            ["David"] = (0, 0),
            ["Eve"] = (0, 0),
            ["Frank"] = (0, 0),
        }));
    }

    [Test]
    public void CollectionField_Projection_CountIf_WithExpressionMatchesOneArgumentForm()
    {
        var data = _db.Query("User")
            .Select("Name", "Members.CountIf(Name like <Bob>)", "Members.CountIf(Id, Name like <Bob>)")
            .ToList();

        Assert.That(data.Select(record => (
            Name: (string)record["Name"]!,
            OneArgument: Convert.ToInt32(record["Members.CountIf(Name like <Bob>)"]),
            TwoArguments: Convert.ToInt32(record["Members.CountIf(Id, Name like <Bob>)"])))
            .All(row => row.OneArgument == row.TwoArguments), Is.True);
    }

    [Test]
    public void CollectionField_Projection_FilteredCount()
    {
        var query = _db.Query(QueryDefinitionOQueryParser.Parse("""
            User: Id, Name, Members.Name, Members.Where(Name like <Bob>).Count(), Members.Where(Name like <David>).Count()
            """));
        var data = query.ToList();

        var actualValues = data
            .GroupBy(record => (string)record["Name"]!)
            .ToDictionary(
                group => group.Key,
                group => (
                    Bob: Convert.ToInt32(group.First()["Members.Where(Name like <Bob>).Count()"]),
                    David: Convert.ToInt32(group.First()["Members.Where(Name like <David>).Count()"])));

        Assert.That(actualValues, Is.EqualTo(new Dictionary<string, (int Bob, int David)>
        {
            ["Alice"] = (1, 0),
            ["Bob"] = (0, 1),
            ["Charlie"] = (0, 0),
            ["David"] = (0, 0),
            ["Eve"] = (0, 0),
            ["Frank"] = (0, 0),
        }));
    }

    [Test]
    public void CollectionField_Projection_FilteredCount_WithExpressionMatchesOneArgumentForm()
    {
        var data = _db.Query(QueryDefinitionOQueryParser.Parse("""
            User: Name, Members.Where(Name like <Bob>).Count(), Members.Where(Name like <Bob>).Count(Id)
            """)).ToList();

        Assert.That(data.Select(record => (
            Name: (string)record["Name"]!,
            OneArgument: Convert.ToInt32(record["Members.Where(Name like <Bob>).Count()"]),
            TwoArguments: Convert.ToInt32(record["Members.Where(Name like <Bob>).Count(Id)"])))
            .All(row => row.OneArgument == row.TwoArguments), Is.True);
    }

    [Test]
    public void CollectionField_Projection_ConditionalAggregates()
    {
        var query = _db.Query(QueryDefinitionOQueryParser.Parse("""
            User: Name, Members.Where(Name like <Bob>).Count(), Members.Where(Name like <Bob>).Sum(Age), Members.Where(Name like <Bob>).Avg(Age), Members.Where(Name like <Bob>).Min(Age), Members.Where(Name like <Bob>).Max(Age)
            """));
        var data = query.ToList().ToDictionary(
            record => (string)record["Name"]!,
            record => new
            {
                Count = Convert.ToInt32(record["Members.Where(Name like <Bob>).Count()"]),
                Sum = Convert.ToInt32(record["Members.Where(Name like <Bob>).Sum(Age)"]),
                Average = Convert.ToInt32(record["Members.Where(Name like <Bob>).Avg(Age)"]),
                Minimum = Convert.ToInt32(record["Members.Where(Name like <Bob>).Min(Age)"]),
                Maximum = Convert.ToInt32(record["Members.Where(Name like <Bob>).Max(Age)"])
            });

        Assert.That(data["Alice"], Is.EqualTo(new
        {
            Count = 1,
            Sum = 31,
            Average = 31,
            Minimum = 31,
            Maximum = 31
        }));
        Assert.That(data["Bob"], Is.EqualTo(new
        {
            Count = 0,
            Sum = 0,
            Average = 0,
            Minimum = 0,
            Maximum = 0
        }));
    }

    [Test]
    public void CollectionField_Projection_Count_Nested()
    {
        var query = _db.Query("User").Select("Name", "Members.Members.Count(Id)");
        var data = query.ToList();

        Assert.That(data, Is.Not.Empty);
        Assert.That(data.All(record => record.ContainsKey("Members.Members.Count(Id)")), Is.True);
    }

    [Test]
    public void CollectionField_Projection_Count_NestedWithoutArgument_MatchesCountOfId()
    {
        var data = _db.Query("User")
            .Select("Name", "Members.Count()", "Members.Members.Count()", "Members.Members.Count(Id)")
            .ToList();

        Assert.That(data, Is.Not.Empty);
        Assert.That(
            data.All(record => Convert.ToDecimal(record["Members.Members.Count()"] ?? 0m) ==
                               Convert.ToDecimal(record["Members.Members.Count(Id)"] ?? 0m)),
            Is.True);
    }

    [Test]
    public void CollectionField_Projection_RootCount_MatchesReceiverForm_WithSkip()
    {
        var data = _db.Query("User")
            .Select("Name", "Count(Members)", "Members.Count()", "Count(Members.Members)", "Members.Members.Count(Id)")
            .Skip(2)
            .Take(10)
            .ToList();

        Assert.That(data, Is.Not.Empty);
        Assert.That(data.All(record => Equals(record["Count(Members)"], record["Members.Count()"])), Is.True);
        Assert.That(
            data.All(record => Equals(record["Count(Members.Members)"], record["Members.Members.Count(Id)"])),
            Is.True);
    }

    [Test]
    public void CollectionAggregate_IsIndependentOfCollectionDetailProjection()
    {
        var countOnly = _db.Query("User")
            .Select("Id", "Members.Count(Id)")
            .ToList()
            .ToDictionary(
                record => Convert.ToInt32(record["Id"]),
                record => record["Members.Count(Id)"]);

        var withMemberName = _db.Query("User")
            .Select("Id", "Members.Name", "Members.Count(Id)")
            .ToList();

        Assert.That(withMemberName, Is.Not.Empty);
        Assert.That(
            withMemberName.All(record =>
                Equals(
                    record["Members.Count(Id)"],
                    countOnly[Convert.ToInt32(record["Id"])])),
            Is.True);
    }

    // Members of each manager, read from the Manager relation: a user's members are the users whose Manager is that user.
    private static Dictionary<string, List<(string Name, int Age)>> MembersByManagerName(IReadOnlyList<Dictionary<string, object?>> users)
    {
        var nameById = users.ToDictionary(row => Convert.ToInt64(row["Id"]), row => (string)row["Name"]!);
        return users
            .Where(row => row["Manager.Id"] is not null)
            .GroupBy(row => nameById[Convert.ToInt64(row["Manager.Id"])])
            .ToDictionary(
                group => group.Key,
                group => group.Select(row => ((string)row["Name"]!, Convert.ToInt32(row["Age"]))).ToList());
    }

    private Dictionary<string, List<(string Name, int Age)>> ManagerMembers()
        => MembersByManagerName(_db.Query("User").Select("Id", "Name", "Age", "Manager.Id").ToList());

    [Test]
    public void CollectionChain_WhereAggregate_MatchesMemberOracle()
    {
        var members = ManagerMembers();
        var chained = _db.Query(QueryDefinitionOQueryParser.Parse("""
            User: Name,
              Members.Where(Name like <Bob>).Count() BobCount,
              Members.Where(Name like <Bob>).Sum(Age) BobAge
            """)).ToList();

        Assert.That(chained, Is.Not.Empty);
        foreach (var row in chained)
        {
            var bobs = members.GetValueOrDefault((string)row["Name"]!, []).Where(member => member.Name == "Bob").ToList();
            Assert.That(Convert.ToInt32(row["BobCount"]), Is.EqualTo(bobs.Count));
            Assert.That(ToDecimal(row["BobAge"]), Is.EqualTo(bobs.Count == 0 ? null : (decimal?)bobs.Sum(member => member.Age)));
        }
    }

    [Test]
    public void CollectionChain_SelectWithoutGroupKeys_ExpandsToOneColumnPerAggregate()
    {
        var members = ManagerMembers();
        var chained = _db.Query(QueryDefinitionOQueryParser.Parse("""
            User: Name,
              Members.Where(Name like <Bob>).Select(Count(), Max(Age))
            """)).ToList();

        Assert.That(chained, Is.Not.Empty);
        foreach (var row in chained)
        {
            var bobs = members.GetValueOrDefault((string)row["Name"]!, []).Where(member => member.Name == "Bob").ToList();
            var values = row.Where(pair => pair.Key != "Name").Select(pair => ToDecimal(pair.Value)).ToList();
            Assert.That(values, Is.EquivalentTo(new decimal?[]
            {
                bobs.Count,
                bobs.Count == 0 ? null : bobs.Max(member => member.Age),
            }));
        }
    }

    [Test]
    public void CollectionChain_SelectWithGroupKey_RejectsItemsThatAreNeitherFieldsNorAggregates()
    {
        Assert.That(
            () => QueryDefinitionOQueryParser.Parse("User: Name, Members.Where(Age > <30>).Select(Name, Foo(Age))"),
            Throws.TypeOf<FormatException>().With.Message.Contains("neither a field nor an aggregate"));
    }

    [Test]
    public void CollectionChain_CountDistinct_MatchesMemberOracle()
    {
        var members = ManagerMembers();
        var chained = _db.Query(QueryDefinitionOQueryParser.Parse("""
            User: Name,
              Members.Where(Age > <0>).Count(distinct Name) Distinct
            """)).ToList();

        Assert.That(chained, Is.Not.Empty);
        foreach (var row in chained)
        {
            var expected = members.GetValueOrDefault((string)row["Name"]!, [])
                .Where(member => member.Age > 0)
                .Select(member => member.Name)
                .Distinct()
                .Count();
            Assert.That(Convert.ToInt32(row["Distinct"]), Is.EqualTo(expected));
        }
    }

    [Test]
    public void CollectionChain_FluentWhereCount_MatchesMemberOracle()
    {
        var members = ManagerMembers();
        var chained = _db.Query("User")
            .Select(e => new Dictionary<string, object?>
            {
                { "Name", "Name" },
                { "BobCount", e.Query("Members").Where(x => x["Name"] == "Bob").Count("Id") },
            })
            .ToList();

        Assert.That(chained, Is.Not.Empty);
        foreach (var row in chained)
        {
            var expected = members.GetValueOrDefault((string)row["Name"]!, []).Count(member => member.Name == "Bob");
            Assert.That(Convert.ToInt32(row["BobCount"]), Is.EqualTo(expected));
        }
    }

    [Test]
    public void CollectionChain_FluentWhereSumMinMax_MatchMemberOracle()
    {
        var members = ManagerMembers();
        var chained = _db.Query("User")
            .Select(e => new Dictionary<string, object?>
            {
                { "Name", "Name" },
                { "BobSum", e.Query("Members").Where(x => x["Name"] == "Bob").Sum("Age") },
                { "BobMin", e.Query("Members").Where(x => x["Name"] == "Bob").Min("Age") },
                { "BobMax", e.Query("Members").Where(x => x["Name"] == "Bob").Max("Age") },
            })
            .ToList();

        Assert.That(chained, Is.Not.Empty);
        foreach (var row in chained)
        {
            var bobs = members.GetValueOrDefault((string)row["Name"]!, []).Where(member => member.Name == "Bob").ToList();
            Assert.That(ToDecimal(row["BobSum"]), Is.EqualTo(bobs.Count == 0 ? null : (decimal?)bobs.Sum(member => member.Age)));
            Assert.That(ToDecimal(row["BobMin"]), Is.EqualTo(bobs.Count == 0 ? null : (decimal?)bobs.Min(member => member.Age)));
            Assert.That(ToDecimal(row["BobMax"]), Is.EqualTo(bobs.Count == 0 ? null : (decimal?)bobs.Max(member => member.Age)));
        }
    }

    private static decimal? ToDecimal(object? value)
        => value is null or DBNull ? null : Convert.ToDecimal(value);

    [Test]
    public void CollectionChain_FluentStringSelect_AcceptsChainText()
    {
        var chained = _db.Query("User")
            .Select("Name", "Members.Where(Name like <Bob>).Count()")
            .ToList();
        var text = _db.Query(QueryDefinitionOQueryParser.Parse("""
            User: Name, Members.Where(Name like <Bob>).Count()
            """)).ToList();

        Assert.That(chained.Select(row => Convert.ToInt32(row["Members.Where(Name like <Bob>).Count()"])).ToList(),
            Is.EqualTo(text.Select(row => Convert.ToInt32(row["Members.Where(Name like <Bob>).Count()"])).ToList()));
    }

    [Test]
    public void CollectionChain_RootWhereCount_CountsRootRowsMatchingPredicate()
    {
        var data = _db.Query(QueryDefinitionOQueryParser.Parse("""
            User: Where(Age > <30>).Count() OlderCount
            """)).ToList();
        var expected = _db.Query("User").Select("Id", "Age").ToList()
            .Count(row => Convert.ToInt32(row["Age"]) > 30);

        Assert.That(data, Has.Count.EqualTo(1));
        Assert.That(Convert.ToInt32(data[0]["OlderCount"]), Is.EqualTo(expected));
    }

    [Test]
    public void CollectionChain_ProjectionWithoutAlias_UsesChainTextAsColumnName()
    {
        var data = _db.Query(QueryDefinitionOQueryParser.Parse("""
            User: Name, Members.Where(Name like <Bob>).Count()
            """)).ToList();

        Assert.That(data.SelectMany(row => row.Keys).Distinct(),
            Does.Contain("Members.Where(Name like <Bob>).Count()"));
    }

    [Test]
    public void CollectionChain_BareFilteredField_ExpandsOneRowPerMatchingChild()
    {
        var members = ManagerMembers();
        var rows = _db.Query(QueryDefinitionOQueryParser.Parse("""
            User: Name, Members.Where(Name like <Bob>).Age
            """)).ToList();

        var expected = new List<string>();
        foreach (var user in _db.Query("User").Select("Name").ToList())
        {
            var name = (string)user["Name"]!;
            var bobs = members.GetValueOrDefault(name, []).Where(member => member.Name == "Bob").ToList();
            if (bobs.Count == 0)
                expected.Add($"{name}|~");
            expected.AddRange(bobs.Select(bob => $"{name}|{bob.Age}"));
        }

        var actual = rows.Select(row =>
        {
            var age = row.Keys.Single(key => key != "Name");
            return $"{row["Name"]}|{(row[age] is null ? "~" : Convert.ToInt32(row[age]).ToString())}";
        });
        Assert.That(actual.Order().ToList(), Is.EqualTo(expected.Order().ToList()));
    }

    [Test]
    public void CollectionChain_SelectWithGroupKey_ExpandsOneRowPerGroup()
    {
        var members = ManagerMembers();
        var rows = _db.Query(QueryDefinitionOQueryParser.Parse("""
            User: Name, Members.Where(Age > <0>).Select(Name, Count(), Sum(Age))
            """)).ToList();

        var expected = new List<string>();
        foreach (var user in _db.Query("User").Select("Name").ToList())
        {
            var name = (string)user["Name"]!;
            var matching = members.GetValueOrDefault(name, []).Where(member => member.Age > 0).ToList();
            if (matching.Count == 0)
            {
                expected.Add($"{name}|~|0|~");
                continue;
            }
            expected.AddRange(matching
                .GroupBy(member => member.Name)
                .Select(group => $"{name}|{group.Key}|{group.Count()}|{group.Sum(member => member.Age)}"));
        }

        const string groupColumn = "Members.Where(Age > <0>).Select(Name).Name";
        const string countColumn = "Members.Where(Age > <0>).Select(Name, Count())";
        const string sumColumn = "Members.Where(Age > <0>).Select(Name, Sum(Age))";
        var actual = rows.Select(row => string.Join("|",
            row["Name"],
            row[groupColumn] ?? "~",
            Convert.ToInt32(row[countColumn] ?? 0),
            row[sumColumn] is null ? "~" : Convert.ToInt32(row[sumColumn]).ToString()));
        Assert.That(actual.Order().ToList(), Is.EqualTo(expected.Order().ToList()));
    }

    [Test]
    public void CollectionField_Projection_SumOfNestedCountIf_MatchesIndependentCount()
    {
        var users = _db.Query("User").Select("Id", "Name", "ManagerId", "Age").ToList();
        var expected = users.ToDictionary(
            manager => (string)manager["Name"]!,
            manager => users
                .Where(member => IsManagedBy(member, manager))
                .Sum(member => users.Count(report =>
                    IsManagedBy(report, member) && Convert.ToInt32(report["Age"]) > 30)));

        var actual = _db.Query("User")
            .Select("Name", "Members.Sum(Members.CountIf(Age > <30>))")
            .ToList()
            .ToDictionary(
                e => (string)e["Name"]!,
                e => Convert.ToInt32(e["Members.Sum(Members.CountIf(Age > <30>))"] ?? 0));

        Assert.That(actual, Is.EqualTo(expected));
    }

    [Test]
    public void CollectionField_Projection_SumOfNestedFilteredCount_MatchesIndependentCount()
    {
        var users = _db.Query("User").Select("Id", "Name", "ManagerId", "Age").ToList();
        var expected = users.ToDictionary(
            manager => (string)manager["Name"]!,
            manager => users
                .Where(member => IsManagedBy(member, manager))
                .Sum(member => users.Count(report =>
                    IsManagedBy(report, member) && Convert.ToInt32(report["Age"]) > 30)));

        var actual = _db.Query("User")
            .Select("Name", "Members.Sum(Members.Where(Age > <30>).Count())")
            .ToList()
            .ToDictionary(
                e => (string)e["Name"]!,
                e => Convert.ToInt32(e["Members.Sum(Members.Where(Age > <30>).Count())"] ?? 0));

        Assert.That(actual, Is.EqualTo(expected));
    }

    private static bool IsManagedBy(IDictionary<string, object?> member, IDictionary<string, object?> manager)
        => member["ManagerId"] is not null &&
            Convert.ToInt32(member["ManagerId"]) == Convert.ToInt32(manager["Id"]);

    [Test]
    public void CollectionField_Projection_SumOfNestedSum_ReturnsTotalsOfMemberTotals()
    {
        var data = _db.Query("User")
            .Select("Name", "Members.Sum(Members.Sum(Age))")
            .ToList();

        var actualValues = data.ToDictionary(
            e => (string)e["Name"]!,
            e => Convert.ToInt32(e["Members.Sum(Members.Sum(Age))"] ?? 0));

        Assert.That(actualValues, Is.EqualTo(new Dictionary<string, int>
        {
            ["Alice"] = 35,
            ["Bob"] = 49,
            ["Charlie"] = 0,
            ["David"] = 0,
            ["Eve"] = 0,
            ["Frank"] = 0,
        }));
    }

    [Test]
    public void CollectionField_Projection_SumOfNestedCount_ReturnsTotalsOfMemberCounts()
    {
        var data = _db.Query("User")
            .Select("Name", "Members.Sum(Members.Count(Id))")
            .ToList();

        var actualValues = data.ToDictionary(
            e => (string)e["Name"]!,
            e => Convert.ToInt32(e["Members.Sum(Members.Count(Id))"] ?? 0));

        Assert.That(actualValues, Is.EqualTo(new Dictionary<string, int>
        {
            ["Alice"] = 1,
            ["Bob"] = 2,
            ["Charlie"] = 0,
            ["David"] = 0,
            ["Eve"] = 0,
            ["Frank"] = 0,
        }));
    }

    [Test]
    public void CollectionField_Projection_ChainsAggregate()
    {
        var query = _db.Query("User")
            .Select(
                "Name",
                "Members.Sum(Age).Avg().Sum()");

        var data = query.ToList();

        Assert.That(data, Is.Not.Empty);
    }

    [Test]
    public void CollectionField_Projection_AggregateCanUseFluentFunction()
    {
        var query = _db.QueryOqr("""
            User:
                Name,
                Members.Sum(Age).Round(<1>) RoundedAge
            """);

        var data = query.ToList().ToDictionary(
            record => (string)record["Name"]!,
            record => Convert.ToDecimal(record["RoundedAge"]));

        Assert.That(data, Is.EqualTo(new Dictionary<string, decimal>
        {
            ["Alice"] = 59m,
            ["Bob"] = 35m,
            ["Charlie"] = 0m,
            ["David"] = 49m,
            ["Eve"] = 0m,
            ["Frank"] = 0m,
        }));
    }

    [Test]
    public void OQuery_ContextCollection_ResolvesFluentAggregateWithAlias()
    {
        var query = _db.QueryOqr("""
            UserRows is User:
                Id,
                Name,
                Age,
                ManagerId
            User:
              Join UserRows r On Id = r.ManagerId
              Select Id,
                Name Manager,
                r.Name Members,
                r.Count(Id) MemberCount
            """);

        var expected = _db.Query("User")
            .Select("Id", "Members.Count(Id)")
            .ToList()
            .ToDictionary(
                record => Convert.ToInt32(record["Id"]),
                record => record["Members.Count(Id)"]);
        var data = query.ToList();

        Assert.That(
            data.All(record =>
                Equals(
                    record["MemberCount"],
                    expected[Convert.ToInt32(record["Id"])])),
            Is.True);
    }

    [Test]
    public void OQuery_ContextCollection_ResolvesMultipleFluentCountIfAggregates()
    {
        var query = _db.QueryOqr("""
            UserRows is User:
                Id,
                Name,
                Age,
                ManagerId
            User:
              Join UserRows r On Id = r.ManagerId
              Select Id,
                Name,
                r.CountIf(Name like <Bob>) BobMembers,
                r.SumIf(Age, Name like <Bob>) BobAgeTotal,
                r.AvgIf(Age, Name like <Bob>) BobAgeAverage,
                r.MinIf(Age, Name like <Bob>) BobYoungest,
                r.MaxIf(Age, Name like <Bob>) BobOldest
            """);

        var data = query.ToList()
            .GroupBy(record => (string)record["Name"]!)
            .ToDictionary(
                group => group.Key,
                group => (
                    Count: Convert.ToInt32(group.First()["BobMembers"]),
                    Sum: Convert.ToInt32(group.First()["BobAgeTotal"]),
                    Average: Convert.ToInt32(group.First()["BobAgeAverage"]),
                    Minimum: Convert.ToInt32(group.First()["BobYoungest"]),
                    Maximum: Convert.ToInt32(group.First()["BobOldest"])));

        Assert.That(data["Alice"], Is.EqualTo((1, 31, 31, 31, 31)));
        Assert.That(data["Bob"], Is.EqualTo((0, 0, 0, 0, 0)));
        Assert.That(data["David"], Is.EqualTo((0, 0, 0, 0, 0)));
    }

    [Test]
    public void OQuery_ContextCollection_ResolvesMultipleFluentFilteredCountAggregates()
    {
        var query = _db.QueryOqr("""
            UserRows is User:
                Id,
                Name,
                Age,
                ManagerId
            User:
              Join UserRows r On Id = r.ManagerId
              Select Id,
                Name,
                r.Where(Name like <Bob>).Count() BobMembers,
                r.Where(Name like <Bob>).Sum(Age) BobAgeTotal,
                r.Where(Name like <Bob>).Avg(Age) BobAgeAverage,
                r.Where(Name like <Bob>).Min(Age) BobYoungest,
                r.Where(Name like <Bob>).Max(Age) BobOldest
            """);

        var data = query.ToList()
            .GroupBy(record => (string)record["Name"]!)
            .ToDictionary(
                group => group.Key,
                group => (
                    Count: Convert.ToInt32(group.First()["BobMembers"]),
                    Sum: Convert.ToInt32(group.First()["BobAgeTotal"]),
                    Average: Convert.ToInt32(group.First()["BobAgeAverage"]),
                    Minimum: Convert.ToInt32(group.First()["BobYoungest"]),
                    Maximum: Convert.ToInt32(group.First()["BobOldest"])));

        Assert.That(data["Alice"], Is.EqualTo((1, 31, 31, 31, 31)));
        Assert.That(data["Bob"], Is.EqualTo((0, 0, 0, 0, 0)));
        Assert.That(data["David"], Is.EqualTo((0, 0, 0, 0, 0)));
    }

    [Test]
    public void OQuery_EntityCollection_ResolvesFluentAggregateWithAlias()
    {
        var query = _db.QueryOqr("""
            User:
              Join User r On Id = r.ManagerId
              Select Id,
                Name Manager,
                r.Name Members,
                r.Count(Id) MemberCount,
                r.Sum(r.Id) MemberSum,
                r.Avg(r.Id) MemberAverage,
                r.Min(r.Id) MemberMinimum,
                r.Max(r.Id) MemberMaximum
            """);

        var expected = _db.Query("User")
            .Select("Id", "Members.Count(Id)")
            .ToList()
            .ToDictionary(
                record => Convert.ToInt32(record["Id"]),
                record => record["Members.Count(Id)"]);
        var data = query.ToList();

        Assert.That(
            data.All(record =>
                Equals(
                    record["MemberCount"],
                    expected[Convert.ToInt32(record["Id"])])),
            Is.True);
    }

    [Test]
    public void OQuery_EntityCollection_ResolvesMultipleFluentCountIfAggregates()
    {
        var query = _db.QueryOqr("""
            User:
              Join User r On Id = r.ManagerId
              Select Id,
                Name,
                r.CountIf(Name like <Bob>) BobMembers,
                r.SumIf(Age, Name like <Bob>) BobAgeTotal,
                r.AvgIf(Age, Name like <Bob>) BobAgeAverage,
                r.MinIf(Age, Name like <Bob>) BobYoungest,
                r.MaxIf(Age, Name like <Bob>) BobOldest
            """);

        var data = query.ToList()
            .GroupBy(record => (string)record["Name"]!)
            .ToDictionary(
                group => group.Key,
                group => (
                    Count: Convert.ToInt32(group.First()["BobMembers"]),
                    Sum: Convert.ToInt32(group.First()["BobAgeTotal"]),
                    Average: Convert.ToInt32(group.First()["BobAgeAverage"]),
                    Minimum: Convert.ToInt32(group.First()["BobYoungest"]),
                    Maximum: Convert.ToInt32(group.First()["BobOldest"])));

        Assert.That(data["Alice"], Is.EqualTo((1, 31, 31, 31, 31)));
        Assert.That(data["Bob"], Is.EqualTo((0, 0, 0, 0, 0)));
        Assert.That(data["David"], Is.EqualTo((0, 0, 0, 0, 0)));
    }

    [Test]
    public void OQuery_EntityCollection_ResolvesMultipleFluentFilteredCountAggregates()
    {
        var query = _db.QueryOqr("""
            User:
              Join User r On Id = r.ManagerId
              Select Id,
                Name,
                r.Where(Name like <Bob>).Count() BobMembers,
                r.Where(Name like <Bob>).Sum(Age) BobAgeTotal,
                r.Where(Name like <Bob>).Avg(Age) BobAgeAverage,
                r.Where(Name like <Bob>).Min(Age) BobYoungest,
                r.Where(Name like <Bob>).Max(Age) BobOldest
            """);

        var data = query.ToList()
            .GroupBy(record => (string)record["Name"]!)
            .ToDictionary(
                group => group.Key,
                group => (
                    Count: Convert.ToInt32(group.First()["BobMembers"]),
                    Sum: Convert.ToInt32(group.First()["BobAgeTotal"]),
                    Average: Convert.ToInt32(group.First()["BobAgeAverage"]),
                    Minimum: Convert.ToInt32(group.First()["BobYoungest"]),
                    Maximum: Convert.ToInt32(group.First()["BobOldest"])));

        Assert.That(data["Alice"], Is.EqualTo((1, 31, 31, 31, 31)));
        Assert.That(data["Bob"], Is.EqualTo((0, 0, 0, 0, 0)));
        Assert.That(data["David"], Is.EqualTo((0, 0, 0, 0, 0)));
    }

    [Test]
    public void OQuery_CollectionField_Projection_Count()
    {
        var definition = QueryDefinitionOQueryParser.Parse(
            "User: Id, Name, Members.Count(Id) TotalMembers");
        var data = _db.Query(definition).ToList();

        var actualValues = data.ToDictionary(
            e => (string)e["Name"]!,
            e => Convert.ToInt32(e["TotalMembers"]));

        Assert.That(actualValues, Is.EqualTo(new Dictionary<string, int>
        {
            ["Alice"] = 2,
            ["Bob"] = 1,
            ["Charlie"] = 0,
            ["David"] = 2,
            ["Eve"] = 0,
            ["Frank"] = 0,
        }));
    }

    [Test]
    public void OQuery_GroupedAggregateExpression_WithFunctionReceiver_Rounds()
    {
        var definition = QueryDefinitionOQueryParser.Parse(
            "User: Name, (Where(Age >= 30).Count() * 100.0 / Count(Id)).Round(2) OldPercent");
        var data = _db.Query(definition).ToList();

        var actualValues = data.ToDictionary(
            e => (string)e["Name"]!,
            e => Convert.ToDecimal(e["OldPercent"]));

        Assert.That(actualValues["Alice"], Is.EqualTo(100m));
        Assert.That(actualValues["Charlie"], Is.EqualTo(0m));
    }

    //[Test]
    //public void Count()
    //{
    //    var count = _db.Query("user")
    //        .Select("Id", "ManagerId", "SchoolId", "Name", "Age", "Birthday", "IsMale")
    //        .Count();
    //    Assert.AreEqual(count, 6);

    //    count = _db.Query("user").Count();
    //    Assert.AreEqual(count, 6);

    //    count = (int)_db.Query("Student").Aggregate("TotalMembers");
    //    Assert.AreEqual(count, 6);

    //    var val1 = _db.Query("Student").Aggregate("CountAgeWithNam");
    //    var val2 = _db.Query("Student").Where(e => e["Name"] == "Nam").Count();
    //    Assert.AreEqual(val1, val2);
    //}

    //[Test]
    //public void ProjectValue()
    //{
    //    var val1 = _db.Query("Student").Aggregate("TotalMembers");
    //    var val2 = _db.Query("Student").Count();
    //    Assert.AreEqual(val1, 6);
    //    Assert.AreEqual(val1, val2);

    //    var val = _db.Query("Student").Aggregate("TotalAges");
    //    var ages = _db.Query("Student").Select("Age").ToList().Sum(e => (int)e["Age"]!);
    //    Assert.AreEqual(val, ages);
    //}

    //[Test]
    //public void ProjectByText()
    //{
    //    var query = _db.Query("User")
    //        .Select(e => new Dictionary<string, object?>{
    //                { "Name", "Name" },
    //                { "Total0", "Members.TotalMembers"},
    //                { "Total1", e["Members.TotalMembers"]},
    //                { "Total2", e.Query("Members").Count()},
    //                { "Total3", e.Query("Members").Aggregate("TotalMembers")}
    //        });

    //    var queryString = query.ToString();
    //    var data = query.ToList();

    //    foreach (var e in data)
    //    {
    //        Assert.AreEqual(e["Total0"], e["Total1"]);
    //        Assert.AreEqual(e["Total1"], e["Total2"]);
    //        Assert.AreEqual(e["Total2"], e["Total3"]);
    //    }
    //}

    //[Test]
    //public void ProjectManyAndMany()
    //{
    //    //var total = _db.Query("User").Aggregate("Members.Members.TotalMembers");
    //    //Assert.AreEqual(total, 3);

    //    var query = _db.Query("User")
    //        .Select(e => new Dictionary<string, object?> {
    //                {"Name", "Name" },
    //                {"Name1", "Members.Name" },
    //                {"Name1.Age", "Members.Age" },
    //                {"Total0", e["Members.TotalAges"]},
    //                {"Total1", e.Query("Members").Aggregate("TotalAges")},
    //        });

    //    var queryString = query.ToString();
    //    var data = query.ToList();

    //    Assert.AreEqual(data.Count, 5);
    //    Assert.AreEqual(data[0]["Total0"], 80);
    //    Assert.AreEqual(data[2]["Total0"], 65);
    //    Assert.AreEqual(data[4]["Total0"], 30);
    //    foreach (var e in data)
    //        Assert.AreEqual(e["Total0"], e["Total1"]);

    //    query = _db.Query("User")
    //        .Select(e => new Dictionary<string, object?> {
    //                {"Name", "Name" },
    //                {"Name1", "Members.Name" },
    //                {"Name1.Age", "Members.Age" },
    //                {"Name2", "Members.Members.Name" },
    //                {"Name2.Age", "Members.Members.Age" },
    //                {"Total0", e["Members.Members.TotalAges"]},
    //                {"Total1", e.Query("Members.Members").Aggregate("TotalAges")},
    //        });

    //    queryString = query.ToString();
    //    data = query.ToList();

    //    Assert.AreEqual(data.Count, 3);
    //    Assert.AreEqual(data[0]["Total0"], 95);
    //    Assert.AreEqual(data[0]["Total1"], 65);
    //    Assert.AreEqual(data[2]["Total0"], 95);
    //    Assert.AreEqual(data[2]["Total1"], 30);
    //}

    //[Test]

    //public void ProjectWithSubFilter1()
    //{
    //    var query = _db.Query("School")
    //        .Select(e => new Dictionary<string, object?>{
    //                { "Name", "Name" },
    //                { "Total1", "Students.CountAgeWithNam"},
    //                { "Total2", e["Students.CountAgeWithNam"]},
    //                { "Total3", e.Query("Students").Where(x => x["Name"] == "Nam").Count()},
    //        });

    //    var queryString = query.ToString();
    //    var data = query.ToList();

    //    foreach (var e in data)
    //    {
    //        Assert.AreEqual(e["Total1"], e["Total2"]);
    //        Assert.AreEqual(e["Total2"], e["Total3"]);
    //    }
    //}

    //[Test]
    //public void ProjectWithSubFilter2()
    //{
    //    var query = _db.Query("User")
    //        .Select(e => new Dictionary<string, object?>{
    //                { "TotalMembers", e.Query("Members").Where(x => x["Name"] == e["Name"]).Count()},
    //        });

    //    var queryString = query.ToString();
    //    var data = query.ToList();

    //    Assert.AreEqual(data.Count, 6);
    //    Assert.AreEqual(data.Where(e => (int)e["TotalMembers"]! > 0).Count(), 1);

    //    query = _db.Query("School")
    //       .Select(e => new Dictionary<string, object?>{
    //                { "School Name", "Name" },
    //                { "Students", e.Query("Students").Where(x => x["Name"] == "Nam").Count()},
    //       })
    //       .Where(e => e["students"] > 0);

    //    queryString = query.ToString();
    //    data = query.ToList();
    //}

    //[Test]
    //public void ComplexProjection2()
    //{
    //    var query = _db.Query("School")
    //        .Select(e => new Dictionary<string, object?>{
    //                { "Name", "Name" },
    //                { "TotalMembers", e.Query("Students").Where(x => x["Age"] > 30).Aggregate("TotalMembers")},
    //                { "TotalAges", e.Query("Students").Where(x => x["Age"] > 20).Aggregate("TotalAges")},
    //        });

    //    var queryString = query.ToString();
    //    var data = query.ToList();

    //    Assert.AreEqual(data.Sum(e => (int)(e["TotalMembers"] ?? 0)), 3);
    //    Assert.AreEqual(data.Sum(e => (int)(e["TotalAges"] ?? 0)), 175);
    //}

    //[Test]
    //public void SimpleFilter()
    //{
    //    var count = _db.Query("user").Where(e => e["Name"] == "Nam").Count();
    //    Assert.AreEqual(count, 2);

    //    count = (int)_db.Query("Student").Where(e => e["Name"] == "Nam").Aggregate("TotalMembers");
    //    Assert.AreEqual(count, 2);
    //}

    //[Test]
    //public void ComplexFilter1()
    //{
    //    var query = _db.Query("User")
    //        .Select(e => new Dictionary<string, object?>{
    //                { "Name", "Name" },
    //                { "TotalMembers", e.Query("Members").Where(x => x["Age"] < 40).Count()},
    //        })
    //        .Where(e => e["TotalMembers"] > 0);

    //    var queryString = query.ToString();
    //    var data = query.ToList();

    //    Assert.AreEqual(data.Count, 3);
    //}

    //[Test]
    //public void ComplexFilter2()
    //{
    //    var query = _db.Query("School")
    //       .Select(e => new Dictionary<string, object?>{
    //                { "Name", "Name" },
    //                { "Total1", e.Query("Students").Where(x => x["Age"] > 30).Aggregate("TotalMembers")},
    //                { "Total2", e.Query("Students").Where(x => x["Age"] > 20).Aggregate("TotalAges")},
    //       })
    //       .Where(e => e["Total1"] >= 2 && e["Total2"] >= 100);

    //    var queryString = query.ToString();
    //    var data = query.ToList();

    //    Assert.AreEqual(data.Count, 1);
    //}

    //[Test]
    //public void ComplexFilter3()
    //{
    //    var query = _db.Query("School")
    //        .Select(e => new Dictionary<string, object?>{
    //                { "Name", "Name" },
    //        })
    //        .Where(e => e.Query("Students").Where(x => x["Age"] < 40).Aggregate("TotalMembers") > 0);

    //    var queryString = query.ToString();
    //    var data = query.ToList();

    //    Assert.AreEqual(data.Count, 2);
    //}

    //[Test]
    //public void RawAggregateFieldWithFilter()
    //{
    //    var data1 = _db.Query("School")
    //        .Select(e => new Dictionary<string, object?>{
    //                { "Total", e["Students.CountAgeWithNam"]},
    //        })
    //        .Where(e => e["Total"] > 0)
    //        .ToList();

    //    var data2 = _db.Query("School")
    //        .Select(e => new Dictionary<string, object?>
    //        {
    //                {"Total", e.Query("Students").Where(x => x["Name"] == "Nam").Count()}
    //        })
    //        .Where(e => e["Total"] > 0)
    //        .ToList();

    //    for (var i = 0; i < data1.Count; i++)
    //        Assert.AreEqual(data1[i]["Total"], data2[i]["Total"]);
    //}
}
