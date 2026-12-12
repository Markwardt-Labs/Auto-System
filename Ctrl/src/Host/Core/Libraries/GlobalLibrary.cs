namespace Markwardt.ControlScript;

/// <summary>
/// The pure global functions: <c>Print</c>, <c>Dump</c>, <c>TypeOf</c>, <c>ToString</c>, <c>ToInteger</c>, <c>ToNumber</c>, <c>Range</c>, <c>Map</c>, <c>Set</c>, <c>Error</c>, the assertions and <c>Retry</c>.
/// </summary>
/// <param name="operations">The value operations.</param>
/// <param name="output">Where <c>Print</c> writes.</param>
/// <param name="clock">The clock <c>Retry</c> waits on.</param>
internal sealed class GlobalLibrary(IValueOperations operations, IOutput output, IClock clock) : IBuiltinLibrary
{
    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.FunctionTaskSlot(string.Empty, "Print(...values)", "Writes the values as one line to the instance log and, when a terminal is attached, to its standard output.", async (arguments, cancellation) =>
        {
            await output.Print(string.Join(' ', arguments.As<ListValue>(0).Items.Select(item => item.ToText())), cancellation);
            return NullValue.Instance;
        });
        registry.FunctionSlot(string.Empty, "Dump(value)", "Returns a readable multi-line description of any value.", arguments => new TextValue(arguments[0].Dump()));
        registry.FunctionSlot(string.Empty, "TypeOf(value)", "The type name of the value as text.", arguments => new TextValue(arguments[0].TypeName));
        registry.FunctionSlot(string.Empty, "ToText(value)", "Converts to text.", arguments => new TextValue(arguments[0].ToText()));
        registry.FunctionSlot(string.Empty, "ToInteger(value, fallback?)", "Converts text, a number or a condition to integer; throws ValueError unless a fallback is given.", arguments => operations.ToInteger(arguments[0], arguments.IsProvided(1) ? arguments[1] : null));
        registry.FunctionSlot(string.Empty, "ToNumber(value, fallback?)", "Converts to a number; text is read in the invariant culture.", arguments => operations.ToNumber(arguments[0], arguments.IsProvided(1) ? arguments[1] : null));
        registry.Function(string.Empty, "Range(first, second?, step = 1)", "A range for use with for: Range(end) or Range(start, end, step).", Range);
        registry.FunctionSlot(string.Empty, "Map(**entries)", "Creates a map from named arguments or a spread of other maps.", arguments => MapValue.Of(arguments.ExtraNamed));
        registry.FunctionSlot(string.Empty, "Set(items = [])", "Creates a set of the distinct items of a list, range or set.", arguments => SetValue.Of(operations.Iterate(arguments[0]).ToList()));
        registry.FunctionSlot(string.Empty, "Error(kind, message, data = null)", "Creates an error value of a kind from ErrorKind or any script enumeration.", arguments =>
            arguments[0] is EnumerationMember kind ? new ErrorValue(kind, arguments.Text(1), arguments[2]) : throw arguments.Mismatch(0, "an enumeration member"));
        registry.FunctionSlot(string.Empty, "Assert(condition, message = \"Assertion failed\")", "Throws AssertionError when the condition is not true.", arguments =>
            operations.IsTrue(arguments[0]) ? NullValue.Instance : throw ScriptException.AssertionError(arguments.Text(1)));
        registry.Function(string.Empty, "AssertEqual(expected, actual)", "Throws AssertionError with a structural description of the difference when the values are not equal.", AssertEqual);
        registry.FunctionTask(string.Empty, "AssertThrows(kind, action)", "Throws AssertionError unless calling the function throws an error of that kind; returns the error.", AssertThrows);
        registry.FunctionTask(string.Empty, "Retry(action, attempts = 3, delay = 1Second, shouldRetry = null)", "Calls the function until it returns without throwing, waiting between attempts.", Retry, true);
        registry.TransientFunctions(string.Empty, ["Dump", "TypeOf", "ToText", "ToInteger", "ToNumber"]);
    }

    private ScriptValue Range(BoundArguments arguments)
    {
        long start = 0;
        long end;
        if (arguments.IsProvided(1))
        {
            start = arguments.Integer(0);
            end = arguments.Integer(1);
        }
        else
        {
            end = arguments.Integer(0);
        }

        long step = arguments.Integer(2);
        return step == 0 ? throw ScriptException.ValueError("A range step cannot be zero") : new RangeValue(start, end, false, step);
    }

    private ScriptValue AssertEqual(BoundArguments arguments)
    {
        ScriptValue expected = arguments[0];
        ScriptValue actual = arguments[1];
        if (expected.ValueEquals(actual))
        {
            return NullValue.Instance;
        }

        (string path, ScriptValue first, ScriptValue second) = FirstDifference(expected, actual, string.Empty);
        string where = path.Length == 0 ? string.Empty : $" at {path}";
        throw ScriptException.AssertionError($"Values are not equal{where}\n  expected: {first.Describe()}\n  actual:   {second.Describe()}", MapValue.Of([new("expected", expected), new("actual", actual)]));
    }

    private (string Path, ScriptValue Expected, ScriptValue Actual) FirstDifference(ScriptValue expected, ScriptValue actual, string path)
    {
        ScriptException.EnsureStack();
        switch (expected, actual)
        {
            case (ListValue first, ListValue second):
                for (int index = 0; index < Math.Min(first.Count, second.Count); index++)
                {
                    if (!first[index].ValueEquals(second[index]))
                    {
                        return FirstDifference(first[index], second[index], $"{path}[{index}]");
                    }
                }

                return (path + " (length)", new IntegerValue(first.Count), new IntegerValue(second.Count));
            case (MapValue first, MapValue second):
                foreach (KeyValuePair<string, ScriptValue> entry in first.Entries)
                {
                    if (!second.Entries.TryGetValue(entry.Key, out ScriptValue? other))
                    {
                        return ($"{path}.{entry.Key}", entry.Value, NullValue.Instance);
                    }

                    if (!entry.Value.ValueEquals(other))
                    {
                        return FirstDifference(entry.Value, other, $"{path}.{entry.Key}");
                    }
                }

                string extra = second.Entries.Keys.First(key => !first.Entries.ContainsKey(key));
                return ($"{path}.{extra}", NullValue.Instance, second.Entries[extra]);
            case (RecordValue first, RecordValue second) when ReferenceEquals(first.Type, second.Type):
                for (int index = 0; index < first.Type.Fields.Count; index++)
                {
                    if (!first.GetAt(index).ValueEquals(second.GetAt(index)))
                    {
                        return FirstDifference(first.GetAt(index), second.GetAt(index), $"{path}.{first.Type.Fields[index].Name}");
                    }
                }

                return (path, expected, actual);
            default:
                return (path, expected, actual);
        }
    }

    private async ValueTask<ScriptValue> AssertThrows(BoundArguments arguments, CancellationToken cancellation = default)
    {
        EnumerationMember kind = arguments[0] as EnumerationMember ?? throw arguments.Mismatch(0, "an enumeration member");
        try
        {
            await arguments.Callable(1).Invoke(CallArguments.Empty, cancellation);
        }
        catch (ScriptException exception)
        {
            return exception.Error.Kind == kind
                ? exception.Error
                : throw ScriptException.AssertionError($"Expected an error of kind {kind.Describe()} but got {exception.Error.Kind.Describe()}: {exception.Message}");
        }

        throw ScriptException.AssertionError($"Expected an error of kind {kind.Describe()} but nothing was thrown");
    }

    private async ValueTask<ScriptValue> Retry(BoundArguments arguments, CancellationToken cancellation = default)
    {
        IScriptCallable action = arguments.Callable(0);
        long attempts = arguments.Integer(1);
        DurationValue delay = arguments.As<DurationValue>(2);
        IScriptCallable? shouldRetry = arguments.OptionalCallable(3);
        for (long attempt = 1; ; attempt++)
        {
            try
            {
                return await action.Invoke(CallArguments.Empty, cancellation);
            }
            catch (ScriptException exception) when (attempt < attempts && exception.Error.Kind.Name != "CancelledError")
            {
                if (shouldRetry is not null && !operations.IsTrue(await shouldRetry.Invoke(CallArguments.Callback(exception.Error), cancellation)))
                {
                    throw;
                }

                await clock.Sleep(delay.ToTimeSpan(), cancellation);
            }
        }
    }
}
