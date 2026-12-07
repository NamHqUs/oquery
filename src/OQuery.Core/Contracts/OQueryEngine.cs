using OQuery.Operations.Modify;
using OQuery.Operations.Read;
using OQuery.QueryDefinitions.Parsers;
using System.Data;

#pragma warning disable IDE0130
namespace OQuery;
#pragma warning restore IDE0130

public class OQueryEngine(
    IDbConnection dbConnection,
    IMetadataProvider metaProvider,
    IFunctionProvider functionProvider,
    ISqlDialect sqlDialect) : IDisposable
{
    private readonly ISqlDialect _sqlDialect = sqlDialect;
    private bool _disposed;

    internal IFunctionProvider FunctionProvider => functionProvider;

    public OQueryEngine(IDbConnection dbConnection, IMetadataProvider metaProvider, ISqlDialect sqlDialect)
        : this(
            dbConnection,
            metaProvider,
            new FunctionProvider(sqlDialect),
            sqlDialect)
    {
    }

    public OQueryEngine(IDbConnection dbConnection, IEnumerable<Entity> entities, ISqlDialect sqlDialect, IEnumerable<SqlFunctionDefintion>? functions = null):
        this(
            dbConnection,
            new MetadataProvider(entities),
            new FunctionProvider(sqlDialect, functions),
            sqlDialect)
    {
    }

    public IOQuery Query(string entity)
    {
        var queryProvider = new OQueryProvider(
            metaProvider,
            functionProvider,
            dbConnection,
            _sqlDialect,
            entity);

        return new OQueryable(queryProvider);
    }

    public IOQuery QueryOqr(string oqr)
        => OQueryableCreator.FromOQueryText(this, oqr);

    public IOQuery QueryOqr(string oqr, string contextName)
        => OQueryableCreator.FromOQueryText(this, oqr, contextName);

    public IOQuery Query(QueryStatement queryRequest)
        => OQueryableCreator.FromDefinition(this, queryRequest);

    /// <summary>
    /// Runs the Update clause of an OQuery text against the rows selected by its Where clause.
    /// </summary>
    public int Update(string oqr, bool confirmMultipleRows = false)
        => Update(QueryDefinitionOQueryParser.ParseUpdate(oqr), confirmMultipleRows);

    /// <summary>Runs an Update statement against the rows selected by its Filter, Joins and Contexts.</summary>
    public int Update(UpdateStatement statement, bool confirmMultipleRows = false)
        => OQueryableCreator.FromDefinition(this, statement.ToSelection())
            .Update(statement.Update, confirmMultipleRows);

    /// <summary>
    /// Runs the Insert clause of an OQuery text. The header lists the fields and each Insert line is one row.
    /// </summary>
    public InsertResult Insert(string oqr)
        => Insert(QueryDefinitionOQueryParser.ParseInsert(oqr));

    /// <summary>Inserts the rows of an Insert statement in one transaction and returns the generated keys of each row.</summary>
    public InsertResult Insert(InsertStatement statement)
        => new InsertOperation(metaProvider, functionProvider, _sqlDialect, dbConnection).Execute(statement);


    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _disposed = true;

            if (disposing)
                dbConnection.Dispose();
        }
    }
}
