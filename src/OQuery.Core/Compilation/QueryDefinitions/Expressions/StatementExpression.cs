using System.Linq.Expressions;

namespace OQuery.Compilation.Expressions;

internal sealed class QueryDefinitionExpression(QueryStatement definition) : Expression
{
    public QueryStatement Definition { get; } = definition;

    public override ExpressionType NodeType => ExpressionType.Extension;
    public override Type Type => typeof(IOQuery);
}
