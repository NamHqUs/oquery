namespace OQuery.UnitTest.Tests.Metadata;

[TestFixture]
public sealed class RelationClassifierTests
{
    [Test]
    public void ForeignKeyHolderGetsLookupAndReferencedSideGetsCollection()
    {
        var entities = Entities(("Orders", ["Id", "CustomerId"]), ("Customers", ["Id"]));

        RelationClassifier.Apply(entities, [new RelationDefinition("Orders", ["CustomerId"], "Customer", "Customers", ["Id"], "Orders")]);

        Assert.That(Relation(entities, "Orders", "Customer").Type, Is.EqualTo(RelationType.Lookup));
        Assert.That(Relation(entities, "Customers", "Orders").Type, Is.EqualTo(RelationType.Collection));
        Assert.That(Relation(entities, "Orders", "Customer").RefEntity, Is.EqualTo("Customers"));
    }

    [Test]
    public void RelationDeclaredWithKeyOnSourceIsFlippedSoTheForeignKeyHolderIsStillTheLookup()
    {
        var entities = Entities(("Orders", ["Id", "CustomerId"]), ("Customers", ["Id"]));

        RelationClassifier.Apply(entities, [new RelationDefinition("Customers", ["Id"], "Orders", "Orders", ["CustomerId"], "Customer")]);

        Assert.That(Relation(entities, "Orders", "Customer").Type, Is.EqualTo(RelationType.Lookup));
        Assert.That(Relation(entities, "Customers", "Orders").Type, Is.EqualTo(RelationType.Collection));
    }

    [Test]
    public void SelfRelationSplitsIntoManagerLookupAndMembersCollection()
    {
        var entities = Entities(("User", ["Id", "ManagerId"]));

        RelationClassifier.Apply(entities, [new RelationDefinition("User", ["Id"], "Members", "User", ["ManagerId"], "Manager")]);

        Assert.That(Relation(entities, "User", "Manager").Type, Is.EqualTo(RelationType.Lookup));
        Assert.That(Relation(entities, "User", "Manager").RefKeys.Single().DbColumn, Is.EqualTo("ManagerId"));
        Assert.That(Relation(entities, "User", "Members").Type, Is.EqualTo(RelationType.Collection));
        Assert.That(Relation(entities, "User", "Members").RefKeys.Single().DbColumn, Is.EqualTo("Id"));
    }

    private static Dictionary<string, Entity> Entities(params (string Name, string[] Fields)[] items)
        => items.ToDictionary(
            item => item.Name,
            item => new Entity(item.Name,
                item.Fields.Select(field => new Field(field, field, DataType.Number, false)).ToList(),
                null, item.Name, [], false),
            StringComparer.OrdinalIgnoreCase);

    private static Relation Relation(Dictionary<string, Entity> entities, string entityName, string relationName)
        => entities[entityName].Relations!.Single(relation => relation.Name == relationName);
}
