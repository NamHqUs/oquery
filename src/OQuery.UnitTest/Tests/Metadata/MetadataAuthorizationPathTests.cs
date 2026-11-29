using OQuery.QueryDefinitions.Parsers;
using OQuery.UnitTest.Setup;

namespace OQuery.UnitTest.Tests.Metadata;

public sealed class MetadataAuthorizationPathTests : TestBase
{
    public MetadataAuthorizationPathTests(DbTarget target) : base(target) { }

    [Test]
    public void JoinedProjectionRequiresPermissionForTheJoinedField()
    {
        var db = CreateDatabase();

        Assert.That(
            () => db.Query("User").Select("Name", "Members.Secret").ToSql(),
            Throws.TypeOf<UnauthorizedAccessException>());
    }
    [Test]
    public void JoinedAggregateRequiresPermissionForItsField()
    {
        var db = CreateDatabase();

        Assert.That(
            () => db.Query("User").Select("Name", "Members.COUNT(Secret)").ToSql(),
            Throws.TypeOf<UnauthorizedAccessException>());
    }
    [Test]
    public void RawCalculatedFieldsAreCheckedAcrossQueryClauses()
    {
        var metadata = new MetadataProvider(
        [
            new Entity(
                "User",
                [
                    new Field("Id"),
                    new Field("Value"),
                    new Field("Calculated", "@Value + 1", IsRawSql: true)
                ])
        ]);
        var db = CreateEngine(metadata);

        Assert.Multiple(() =>
        {
            Assert.That(
                () => db.Query("User").Where(user => user["Calculated"] > 0).ToSql(),
                Throws.Nothing);
            Assert.That(
                () => db.Query("User").OrderBy("Calculated").ToSql(),
                Throws.Nothing);
            Assert.That(
                () => db.Query("User").GroupBy("Calculated").ToSql(),
                Throws.Nothing);
            Assert.That(
                () => db.Query("User").Select("COUNT(Calculated)").ToSql(),
                Throws.Nothing);
            Assert.That(
                () => db.Query(new QueryStatement("User")
                {

                    Projections = QueryDefinitionJsonParser.ParseProjection("COUNT(Calculated) | Total"),
                    Filter = QueryDefinitionJsonParser.ParseFilter("COUNT(Calculated) >= <1>")
                }).ToSql(),
                Throws.Nothing);
        });
    }

    [Test]
    public void FluentCountWildcardIsRejected()
    {
        var db = CreateDatabase();

        Assert.That(
            () => db.Query("User").Count("*"),
            Throws.TypeOf<UnauthorizedAccessException>());
    }

    [Test]
    public void FluentCountAsyncWildcardIsRejected()
    {
        var db = CreateDatabase();

        Assert.ThrowsAsync<UnauthorizedAccessException>(
            async () => await db.Query("User").CountAsync("*"));
    }

    [Test]
    public void CteProjectionCannotBypassFieldAuthorization()
    {
        var metadata = new MetadataProvider(
        [
            new Entity("User", [new Field("Id"), new Field("Secret")])
        ],
        new MetadataFieldAuthorizer(
            [new MetadataFieldPermission("User", ["Id"])],
            accessMode: AccessMode.Allow));
        var db = CreateEngine(metadata);
        var query = new QueryStatement("User")
        {

            Contexts = new Dictionary<string, QueryStatementBase>(StringComparer.OrdinalIgnoreCase)
            {
                ["UserContext"] = new QueryStatement("User")
                    {

                        Projections = [new("Secret")]
                    },
            },
            Joins =
            [
                new JoinDefinition("UserContext", null, null, QueryJoinType.Left),
            ],

            Projections = [new("Id")]
        };

        Assert.That(
            () => db.Query(query).ToSql(),
            Throws.TypeOf<UnauthorizedAccessException>());
    }

    [Test]
    public void UnauthorizedFilterAndSortFieldsAreRejected()
    {
        var metadata = RestrictedUserMetadata();
        var db = CreateEngine(metadata);

        Assert.Multiple(() =>
        {
            Assert.That(
                () => db.Query("User")
                    .Where(user => user["Secret"] == "hidden")
                    .ToSql(),
                Throws.TypeOf<UnauthorizedAccessException>());
            Assert.That(
                () => db.Query("User").OrderBy("Secret").ToSql(),
                Throws.TypeOf<UnauthorizedAccessException>());
        });
    }

    [Test]
    public void UnauthorizedHavingFieldIsRejected()
    {
        var metadata = RestrictedUserMetadata();
        var db = CreateEngine(metadata);
        var query = new QueryStatement("User")
        {

            Projections = QueryDefinitionJsonParser.ParseProjection("Id, COUNT(Id) | Total"),
            Filter = QueryDefinitionJsonParser.ParseFilter("COUNT(Secret) >= <1>")
        };

        Assert.That(
            () => db.Query(query).ToSql(),
            Throws.TypeOf<UnauthorizedAccessException>());
    }

    [Test]
    public void UnauthorizedJoinConditionFieldIsRejected()
    {
        var metadata = RestrictedRelationMetadata();
        var db = CreateEngine(metadata);
        var query = new QueryStatement("User")
        {

            Contexts = new Dictionary<string, QueryStatementBase>(StringComparer.OrdinalIgnoreCase)
            {
                ["MemberContext"] = new QueryStatement("Member")
                    {

                        Projections = [new("Id")]
                    },
            },
            Joins =
            [
                new JoinDefinition("MemberContext", null, new ConditionStatementDefinition(
                        new FieldDefinition("Secret"),
                        BinaryOperator.Equals,
                        new FieldDefinition("Id")), QueryJoinType.Left),
            ],

            Projections = [new("Id")]
        };

        Assert.That(
            () => db.Query(query).ToSql(),
            Throws.TypeOf<UnauthorizedAccessException>());
    }

    [Test]
    public void MultiHopRelationAggregateRequiresTheFinalFieldPermission()
    {
        var metadata = new MetadataProvider(
        [
            new Entity(
                "User",
                [new Field("Id")],
                Relations:
                [
                    new Relation(
                        "Members",
                        "Member",
                        RelationType.Collection,
                        [new RelationItem("Id", "UserId")])
                ]),
            new Entity(
                "Member",
                [new Field("Id"), new Field("UserId")],
                Relations:
                [
                    new Relation(
                        "Tags",
                        "Tag",
                        RelationType.Collection,
                        [new RelationItem("Id", "MemberId")])
                ]),
            new Entity("Tag", [new Field("Id"), new Field("MemberId"), new Field("Secret")])
        ],
        new MetadataFieldAuthorizer(
        [
            new MetadataFieldPermission("User", ["Id"]),
            new MetadataFieldPermission("Member", ["Id"]),
            new MetadataFieldPermission("Tag", ["Id", "MemberId"])
        ],
        accessMode: AccessMode.Allow));
        var db = CreateEngine(metadata);

        Assert.That(
            () => db.Query("User").Select("Members.Tags.COUNT(Secret)").ToSql(),
            Throws.TypeOf<UnauthorizedAccessException>());
    }

    [Test]
    public async Task RawCalculatedFieldWorksThroughAsyncAndTotalQueries()
    {
        var metadata = new MetadataProvider(
        [
            new Entity(
                "User",
                [
                    new Field("Id"),
                    new Field("Name"),
                    new Field("Display", "@Name", IsRawSql: true)
                ],
                DbSchema: UserSchema)
        ]);
        var db = CreateEngine(metadata);
        var query = db.Query("User").Select("Id", "Display").OrderBy("Id");
        var expected = _db.Query("User").Select("Id", "Name").OrderBy("Id").ToList()
            .Select(record => record["Name"])
            .ToArray();

        var rows = await query.ToListAsync();
        Assert.That(rows.Select(record => record["Display"]).ToArray(), Is.EqualTo(expected));

        var (records, total) = await query.ToListWithTotalRecordsAsync();
        Assert.That(records.Select(record => record["Display"]).ToArray(), Is.EqualTo(expected));
        Assert.That(Convert.ToInt64(total), Is.EqualTo(expected.Length));
    }

    [Test]
    public void CountWildcardInQueryDefinitionIsRejected()
    {
        var metadata = RestrictedUserMetadata();
        var db = CreateEngine(metadata);
        var query = new QueryStatement("User")
        {

            Projections = QueryDefinitionJsonParser.ParseProjection("COUNT(*) | Total")
        };

        Assert.That(
            () => db.Query(query).ToSql(),
            Throws.TypeOf<UnauthorizedAccessException>());
    }

    [Test]
    public void RecursiveCteCannotUseDeniedSourceFields()
    {
        var metadata = RestrictedUserMetadata();
        var db = CreateEngine(metadata);
        var query = new QueryStatement("User")
        {

            Contexts = new Dictionary<string, QueryStatementBase>(StringComparer.OrdinalIgnoreCase)
            {
                ["UserTree"] = new QueryStatement("User")
                    {

                        Projections = [new("Id"), new("Secret")]
                    },
            },
            Joins =
            [
                new JoinDefinition("UserTree", null, new ConditionStatementDefinition(
                        new FieldDefinition("Id"),
                        BinaryOperator.Equals,
                        new FieldDefinition("UserTree.Id")), QueryJoinType.Left),
            ],

            Projections = [new("Id")]
        };

        Assert.That(
            () => db.Query(query).ToSql(),
            Throws.TypeOf<UnauthorizedAccessException>());
    }

    [Test]
    public async Task RecursiveCteCannotUseDeniedSourceFieldsAsync()
    {
        var metadata = RestrictedUserMetadata();
        var db = CreateEngine(metadata);
        var query = new QueryStatement("User")
        {

            Contexts = new Dictionary<string, QueryStatementBase>(StringComparer.OrdinalIgnoreCase)
            {
                ["UserTree"] = new QueryStatement("User")
                    {

                        Projections = [new("Id"), new("Secret")]
                    },
            },
            Joins =
            [
                new JoinDefinition("UserTree", null, new ConditionStatementDefinition(
                        new FieldDefinition("Id"),
                        BinaryOperator.Equals,
                        new FieldDefinition("UserTree.Id")), QueryJoinType.Left),
            ],

            Projections = [new("Id")]
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            async () => await db.Query(query).ToListAsync());
    }

    [Test]
    public void PermissionProviderDefaultsAreExplicitlyDistinguished()
    {
        var entity = new Entity("User", [new Field("Id")]);
        var allowAll = new MetadataProvider([entity]);
        var defaultDeny = new MetadataProvider([entity], new MetadataFieldAuthorizer());

        Assert.Multiple(() =>
        {
            Assert.That(allowAll.GetField(allowAll.GetEntity("User"), "Id"), Is.Not.Null);
            Assert.That(
                () => defaultDeny.GetField(defaultDeny.GetEntity("User"), "Id"),
                Throws.TypeOf<UnauthorizedAccessException>());
        });
    }

    [Test]
    public async Task SynchronousAndAsynchronousExecutionReturnTheSameRows()
    {
        var query = _db.Query("User").Select("Id", "Name").OrderBy("Id");

        var synchronous = query.ToList();
        var asynchronous = await query.ToListAsync();

        Assert.That(asynchronous, Is.EqualTo(synchronous));
    }

    private OQueryEngine CreateDatabase()
    {
        var metadata = new MetadataProvider(
        [
            new Entity(
                "User",
                [new Field("Id"), new Field("Name")],
                Relations:
                [
                    new Relation(
                        "Members",
                        "Member",
                        RelationType.Collection,
                        [new RelationItem("Id", "UserId")])
                ]),
            new Entity("Member", [new Field("Id"), new Field("UserId"), new Field("Secret")])
        ],
        new MetadataFieldAuthorizer(
        [
            new MetadataFieldPermission("User", ["Id", "Name"]),
            new MetadataFieldPermission("Member", ["Id"])
        ],
        accessMode: AccessMode.Allow));

        return CreateEngine(metadata);
    }

    // Built on the shared connection and target dialect; not disposed because disposing would close the shared connection.
    private OQueryEngine CreateEngine(MetadataProvider metadata)
        => new(Connection, metadata, _functionProvider, _sqlDialect);

    private string? UserSchema
        => Target.UsesSchemas ? LoadEntities().Single(entity => entity.Name == "User").DbSchema : null;

    private static MetadataProvider RestrictedUserMetadata()
        => new(
        [
            new Entity("User", [new Field("Id"), new Field("Name"), new Field("Secret")])
        ],
        new MetadataFieldAuthorizer(
            [new MetadataFieldPermission("User", ["Id", "Name"])],
            accessMode: AccessMode.Allow));

    private static MetadataProvider RestrictedRelationMetadata()
        => new(
        [
            new Entity("User", [new Field("Id"), new Field("Secret")]),
            new Entity("Member", [new Field("Id"), new Field("Secret")])
        ],
        new MetadataFieldAuthorizer(
        [
            new MetadataFieldPermission("User", ["Id"]),
            new MetadataFieldPermission("Member", ["Id"])
        ],
        accessMode: AccessMode.Allow));
}
