using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Text;

namespace OQuery.UnitTest.Update;

[TestFixture]
internal class UpdateTest
{
    public void UpdateTest1()
    {
        var metadata = new MetadataProvider(
        [
            new Entity("User", [new Field("Id", "Id"), new Field("Name", "Name")])
        ]);
        using var connection = new SqlConnection();
        using var db = new OQueryEngine(connection, metadata, new SqlServerDialect());
        var query = db.Query("User")
            .Where(user => user["Id"] == 1)
            .Update(new Dictionary<string, object>
            {
                ["Name"] = "Updated Name"
            });

    }
}
