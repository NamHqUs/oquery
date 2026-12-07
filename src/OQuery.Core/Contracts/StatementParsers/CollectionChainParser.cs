#pragma warning disable IDE0130
using OQuery;
using System.Text.RegularExpressions;

namespace OQuery.QueryBuilderDto.Parsers;

// Parses collection chains such as Members.Where(Salary > 120000).Sum(Salary).
// A filtered aggregate is lowered to the same node as the equivalent conditional aggregate,
// so Members.Where(p).Sum(x) and Members.SumIf(x, p) produce the same SQL.
internal static class CollectionChainParser
{
    private static readonly Regex RelationPathPattern =
        new(@"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$");

    private static readonly Regex CallPattern =
        new(@"^(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*\(", RegexOptions.CultureInvariant);

    private static readonly Regex KeyPattern = new(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

    private static readonly Regex DistinctPattern =
        new(@"^distinct\b\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Dictionary<string, string> FilteredAggregates = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Count"] = "CountIf",
        ["Sum"] = "SumIf",
        ["Avg"] = "AvgIf",
        ["Average"] = "AvgIf",
        ["Min"] = "MinIf",
        ["Max"] = "MaxIf",
    };

    // Returns true when the whole text is a collection chain: a filtered aggregate, a Select, or a bare filtered field.
    public static bool IsChain(string text)
        => TrySplitChain(text, out _) || (TrySplitHead(text, out _, out _, out var tail) && KeyPattern.IsMatch(tail));

    // Matches Path.Where(p).Field: one row per matching child, with the predicate applied in the join.
    public static bool TryParseField(string text, out CollectionFieldDefinition field)
    {
        field = null!;
        if (!TrySplitHead(text, out var path, out var predicate, out var tail) || !KeyPattern.IsMatch(tail))
            return false;
        if (path.Length == 0)
            throw new FormatException($"Where({predicate}).{tail} requires a collection path before Where.");

        field = new CollectionFieldDefinition(path, predicate, [], new FieldDefinition(tail))
        {
            SurfaceText = text
        };
        return true;
    }

    // Returns true when the whole text is one filtered aggregate chain, e.g. Members.Where(p).Count().
    public static bool TryParseAggregate(string text, out FunctionFieldDefinition aggregate)
    {
        aggregate = null!;
        if (!TrySplitChain(text, out var chain))
            return false;
        if (string.Equals(chain.CallName, "Select", StringComparison.OrdinalIgnoreCase))
            throw new FormatException(
                $"Select(...) on [{chain.Path}] returns several columns and is only valid as a projection.");

        aggregate = BuildAggregate(chain, chain.CallName, chain.CallArguments, text.Trim());
        return true;
    }

    // Expands Members.Where(p).Select(Count(), Sum(x)) into one filtered aggregate per item.
    // Returns false when the text is not a Select chain.
    public static bool TryParseSelect(string text, out List<IFieldDefinition> fields)
    {
        fields = [];
        if (!TrySplitChain(text, out var chain) ||
            !string.Equals(chain.CallName, "Select", StringComparison.OrdinalIgnoreCase))
            return false;

        var items = FieldDefinitionParser.SplitTopLevel(chain.CallArguments, ',')
            .Select(item => item.Trim())
            .Where(item => item.Length > 0)
            .ToList();
        var keys = items.Where(item => KeyPattern.IsMatch(item)).ToList();

        // Without group keys every item is a scalar aggregate over the same filtered set.
        if (keys.Count == 0)
        {
            foreach (var itemText in items)
            {
                if (!TryGetCall(itemText, out var name, out var arguments) || !FilteredAggregates.ContainsKey(name))
                    throw new FormatException(
                        $"Select on [{chain.Path}] supports aggregate items only (Count, Sum, Avg, Min, Max) " +
                        $"unless group keys are listed; [{itemText}] is not an aggregate.");
                fields.Add(BuildAggregate(chain, name, arguments, $"{chain.Prefix}Where({chain.Predicate}).{itemText}"));
            }
        }
        else
        {
            // With group keys each item is one column of a grouped row: one row per group.
            var keysText = string.Join(", ", keys);
            foreach (var itemText in items)
            {
                if (KeyPattern.IsMatch(itemText))
                {
                    fields.Add(new CollectionFieldDefinition(chain.Path, chain.Predicate, keys, new FieldDefinition(itemText))
                    {
                        SurfaceText = $"{chain.Prefix}Where({chain.Predicate}).Select({keysText}).{itemText}"
                    });
                    continue;
                }

                if (!TryGetCall(itemText, out var name, out var arguments) || !FilteredAggregates.ContainsKey(name))
                    throw new FormatException(
                        $"Select on [{chain.Path}] lists group keys and aggregates; [{itemText}] is neither a field nor an aggregate.");
                fields.Add(new CollectionFieldDefinition(chain.Path, chain.Predicate, keys, BuildAggregateItem(name, arguments))
                {
                    SurfaceText = $"{chain.Prefix}Where({chain.Predicate}).Select({keysText}, {itemText})"
                });
            }
        }

        if (fields.Count == 0)
            throw new FormatException($"Select on [{chain.Path}] requires at least one item.");
        return true;
    }

    private static FunctionFieldDefinition BuildAggregate(
        CollectionChain chain,
        string name,
        string argumentsText,
        string surfaceText)
    {
        var (path, predicate) = (chain.Path, chain.Predicate);
        if (!FilteredAggregates.TryGetValue(name, out var conditionalName))
            throw new FormatException($"[{name}] is not a filtered collection aggregate.");

        var arguments = argumentsText.Trim();
        var distinct = DistinctPattern.Match(arguments);
        var isDistinct = distinct.Success;
        if (isDistinct)
            arguments = arguments[distinct.Length..];

        var expressions = arguments.Length == 0
            ? Array.Empty<string>()
            : FieldDefinitionParser.SplitTopLevel(arguments, ',').ToArray();
        var isCount = string.Equals(name, "Count", StringComparison.OrdinalIgnoreCase);
        if (isDistinct && !isCount)
            throw new FormatException($"distinct is only supported by Count, not {name}().");
        if (expressions.Length > 1 || (!isCount && expressions.Length == 0))
            throw new FormatException(
                isCount
                    ? $"Count() on [{path}] accepts at most one expression."
                    : $"{name}() on [{path}] requires one expression.");

        var fieldArguments = expressions
            .Select(FieldDefinitionParser.Parse)
            .Append(new FieldDefinition(predicate))
            .ToArray();
        // An empty path is the root context: the aggregate runs over root rows with the predicate applied.
        var functionName = path.Length == 0 ? conditionalName : $"{path}.{conditionalName}";
        return new FunctionFieldDefinition(functionName, fieldArguments)
        {
            IsDistinct = isDistinct,
            SurfaceText = surfaceText
        };
    }

    // The aggregate of one grouped item, without the predicate: the predicate is applied to the grouped source.
    private static FunctionFieldDefinition BuildAggregateItem(string name, string argumentsText)
    {
        if (!FilteredAggregates.ContainsKey(name))
            throw new FormatException($"[{name}] is not a collection aggregate.");

        var arguments = argumentsText.Trim();
        var distinct = DistinctPattern.Match(arguments);
        var isDistinct = distinct.Success;
        if (isDistinct)
            arguments = arguments[distinct.Length..];

        var isCount = string.Equals(name, "Count", StringComparison.OrdinalIgnoreCase);
        var expressions = arguments.Length == 0
            ? Array.Empty<string>()
            : FieldDefinitionParser.SplitTopLevel(arguments, ',').ToArray();
        if (isDistinct && !isCount)
            throw new FormatException($"distinct is only supported by Count, not {name}().");
        if (expressions.Length > 1 || (!isCount && expressions.Length == 0))
            throw new FormatException($"{name}() requires one expression.");

        var canonical = string.Equals(name, "Average", StringComparison.OrdinalIgnoreCase) ? "Avg" : name;
        return new FunctionFieldDefinition(
            canonical,
            expressions.Select(FieldDefinitionParser.Parse).ToArray())
        {
            IsDistinct = isDistinct
        };
    }

    private static bool TrySplitChain(string text, out CollectionChain chain)
    {
        chain = default;
        if (!TrySplitHead(text, out var path, out var predicate, out var tail) ||
            !TryGetCall(tail, out var callName, out var callArguments))
            return false;

        chain = new CollectionChain(path, predicate, callName, callArguments);
        return true;
    }

    // Splits Path.Where(predicate).tail; the tail is everything after the predicate's dot.
    private static bool TrySplitHead(string text, out string path, out string predicate, out string tail)
    {
        path = string.Empty;
        predicate = string.Empty;
        tail = string.Empty;
        int predicateOpening;
        if (text.StartsWith("Where(", StringComparison.OrdinalIgnoreCase))
        {
            path = string.Empty;
            predicateOpening = "Where".Length;
        }
        else
        {
            var whereIndex = FindTopLevelWhere(text);
            if (whereIndex <= 0)
                return false;

            path = text[..whereIndex].Trim();
            if (!RelationPathPattern.IsMatch(path))
                return false;
            predicateOpening = whereIndex + ".Where".Length;
        }

        var predicateClosing = FindClosingParenthesis(text, predicateOpening);
        if (predicateClosing < 0)
            return false;

        predicate = text[(predicateOpening + 1)..predicateClosing].Trim();
        if (predicate.Length == 0)
            throw new FormatException($"Where() on [{(path.Length == 0 ? "root" : path)}] requires a predicate.");

        var rest = text[(predicateClosing + 1)..].Trim();
        if (!rest.StartsWith('.'))
            return false;

        tail = rest[1..].Trim();
        return true;
    }

    // Matches Name(args) only when the call ends the text, so Name(args).Round(2) is not a call.
    private static bool TryGetCall(string text, out string name, out string arguments)
    {
        name = string.Empty;
        arguments = string.Empty;
        var match = CallPattern.Match(text);
        if (!match.Success)
            return false;

        var opening = match.Length - 1;
        if (FindClosingParenthesis(text, opening) != text.Length - 1)
            return false;

        name = match.Groups["name"].Value;
        arguments = text[(opening + 1)..^1];
        return true;
    }

    private static int FindTopLevelWhere(string text)
    {
        var depth = 0;
        for (var index = 0; index < text.Length; index++)
        {
            switch (text[index])
            {
                case '(':
                    if (depth == 0 && IsWhereAt(text, index))
                        return index - ".Where".Length;
                    depth++;
                    break;
                case ')':
                    depth--;
                    break;
            }
        }

        return -1;
    }

    private static bool IsWhereAt(string text, int openingParenthesis)
        => openingParenthesis >= ".Where".Length &&
           text.AsSpan(openingParenthesis - ".Where".Length, ".Where".Length)
               .Equals(".Where", StringComparison.OrdinalIgnoreCase);

    private static int FindClosingParenthesis(string text, int opening)
    {
        var depth = 0;
        for (var index = opening; index < text.Length; index++)
        {
            if (text[index] == '(')
                depth++;
            else if (text[index] == ')' && --depth == 0)
                return index;
        }

        return -1;
    }

    private readonly record struct CollectionChain(string Path, string Predicate, string CallName, string CallArguments)
    {
        public string Prefix => Path.Length == 0 ? string.Empty : Path + ".";
    }
}
