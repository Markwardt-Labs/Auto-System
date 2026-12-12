namespace Markwardt.ControlScript;

/// <summary>
/// The <c>RegularExpression</c> namespace, on .NET regular expression syntax.
/// </summary>
internal sealed class RegularExpressionLibrary : IBuiltinLibrary
{
    private readonly ConcurrentDictionary<string, Regex> cache = [];

    private ScriptValue Wrap(Func<ScriptValue> body)
    {
        try
        {
            return body();
        }
        catch (RegexParseException exception)
        {
            throw ScriptException.ValueError($"Invalid regular expression: {exception.Message}");
        }
        catch (RegexMatchTimeoutException)
        {
            throw ScriptException.TimeoutError("The regular expression took too long to match");
        }
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "RegularExpression";
        registry.FunctionSlot(owner, "Test(pattern, text)", "True when the pattern matches anywhere.", arguments => Wrap(() => Compile(arguments.Text(0)).IsMatch(arguments.Text(1))));
        registry.FunctionSlot(owner, "Find(pattern, text)", "First match as a RegularExpressionMatch, or null.", arguments => Wrap(() =>
        {
            Regex regex = Compile(arguments.Text(0));
            Match match = regex.Match(arguments.Text(1));
            return match.Success ? ToRecord(regex, match, arguments.As<TextValue>(1)) : NullValue.Instance;
        }));
        registry.FunctionSlot(owner, "FindAll(pattern, text)", "List of matches.", arguments => Wrap(() =>
        {
            Regex regex = Compile(arguments.Text(0));
            TextValue text = arguments.As<TextValue>(1);
            return ListValue.Of(regex.Matches(text.Text).Select(match => (ScriptValue)ToRecord(regex, match, text)));
        }));
        registry.FunctionSlot(owner, "Replace(pattern, text, replacement)", "Replaces every match; the replacement can use $1 and ${Name}.", arguments => Wrap(() => new TextValue(Compile(arguments.Text(0)).Replace(arguments.Text(1), arguments.Text(2)))));
        registry.FunctionSlot(owner, "Split(pattern, text)", "Splits on matches.", arguments => Wrap(() => ListValue.Of(Compile(arguments.Text(0)).Split(arguments.Text(1)).Select(part => (ScriptValue)new TextValue(part)))));
    }

    private Regex Compile(string pattern)
    {
        if (cache.Count > 256)
        {
            cache.Clear();
        }

        return cache.GetOrAdd(pattern, key => new Regex(key, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5)));
    }

    private RecordValue ToRecord(Regex regex, Match match, TextValue text)
    {
        List<ScriptValue> groups = [];
        MapValue named = new();
        for (int index = 1; index < match.Groups.Count; index++)
        {
            Group group = match.Groups[index];
            ScriptValue value = group.Success ? new TextValue(group.Value) : NullValue.Instance;
            groups.Add(value);
            string name = regex.GroupNameFromNumber(index);
            if (!int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out _))
            {
                named.Entries[name] = value;
            }
        }

        return BuiltinRecords.RegularExpressionMatch.Create([new TextValue(match.Value), new IntegerValue(text.ToScalarIndex(match.Index)), ListValue.Of(groups), named], []);
    }
}
