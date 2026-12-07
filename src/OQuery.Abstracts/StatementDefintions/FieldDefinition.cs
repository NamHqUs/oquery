#pragma warning disable IDE0130
namespace OQuery;

public interface IFieldDefinition
{
    MatchOperation Oper { get; }
    string ToText();
}

public record FieldDefinition(MatchOperation Oper , string FieldName) : IFieldDefinition
{
    public FieldDefinition(string fieldName) : this(MatchOperation.Add, fieldName) { }
    public string ToText() => FieldName;
}

public record ConstFieldDefinition(MatchOperation Oper, object? Value) : IFieldDefinition
{
    public ConstFieldDefinition(object? value) : this(MatchOperation.Add, value) { }
    public string ToText() => $"<{Value}>";
}
public record FunctionFieldDefinition(MatchOperation Oper, string FunctionName, IFieldDefinition[] Arguments) : IFieldDefinition
{
    public FunctionFieldDefinition(string functionName, IFieldDefinition[] arguments) : this(MatchOperation.Add, functionName, arguments) { }
    public bool IsDistinct { get; init; }
    /// <summary>A pipeline stage such as <c>Source.Avg()</c>: the aggregate is computed as a window over the source.</summary>
    public bool IsWindow { get; init; }
    /// <summary>The user-facing text of a parsed chain such as <c>Members.Where(p).Sum(x)</c>; the internal name is not shown.</summary>
    public string? SurfaceText { get; init; }
    public string ToText()
    {
        if (SurfaceText is not null)
            return SurfaceText;
        if (IsWindow && Arguments is [var source])
            return $"{(source is GroupFieldDefintion group ? $"({FieldDefinitionHelper.Format(group.Fields)})" : source.ToText())}.{FunctionName}()";

        return $"{FunctionName}({(IsDistinct ? "distinct " : string.Empty)}{string.Join(", ", Arguments.Select(argument =>
            argument is GroupFieldDefintion group
                ? FieldDefinitionHelper.Format(group.Fields)
                : argument.ToText()))})";
    }
}

/// <summary>
/// A row-expanding collection projection such as <c>Members.Where(p).FirstName</c> (one row per matching child)
/// or <c>Members.Where(p).Select(FirstName, Count())</c> (one row per group). <see cref="GroupKeys"/> is empty for the former.
/// </summary>
public record CollectionFieldDefinition(
    MatchOperation Oper,
    string Path,
    string Predicate,
    IReadOnlyList<string> GroupKeys,
    IFieldDefinition Item) : IFieldDefinition
{
    public CollectionFieldDefinition(string path, string predicate, IReadOnlyList<string> groupKeys, IFieldDefinition item)
        : this(MatchOperation.Add, path, predicate, groupKeys, item) { }

    public string SurfaceText { get; init; } = string.Empty;

    public string ToText() => SurfaceText;
}

public record GroupFieldDefintion(MatchOperation Oper, IFieldDefinition[] Fields) : IFieldDefinition
{
    public GroupFieldDefintion(IFieldDefinition[] fields)  : this(MatchOperation.Add, fields) {  }

    public string ToText()
        => FieldDefinitionHelper.Format(Fields);
}

public record ConditionFieldDefinition(MatchOperation Oper, IConditionDefintion Condition) : IFieldDefinition
{
    public ConditionFieldDefinition(IConditionDefintion condition)
        : this(MatchOperation.Add, condition)
    {
    }

    public string ToText() => Condition.ToText();
}

public enum MatchOperation
{
    Add,
    Subtract,
    Multiply,
    Divide,
    Modulus,
    BitwiseAnd,
    BitwiseOr,
}

public static class MatchOperationSymbols
{
    public static string ToSymbol(this MatchOperation operation)
        => operation switch
        {
            MatchOperation.Add => "+",
            MatchOperation.Subtract => "-",
            MatchOperation.Multiply => "*",
            MatchOperation.Divide => "/",
            MatchOperation.Modulus => "%",
            MatchOperation.BitwiseAnd => "&",
            MatchOperation.BitwiseOr => "|",
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unsupported match operation.")
        };
}

internal static class FieldDefinitionHelper
{
    public static string Format(IEnumerable<IFieldDefinition> fields)
        => string.Join(" ", fields.Select((field, index) =>
            $"{(index == 0 ? string.Empty : field.Oper.ToSymbol() + " ")}{FormatOperand(field)}"));

    private static string FormatOperand(IFieldDefinition field)
        => field is GroupFieldDefintion ? $"({field.ToText()})" : field.ToText();
}
