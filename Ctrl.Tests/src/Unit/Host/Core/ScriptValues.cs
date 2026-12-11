namespace Markwardt.ControlScript.Tests;

internal static class V
{
    public static ScriptValue Null => NullValue.Instance;

    public static TextValue S(string text)
        => new(text);

    public static IntegerValue I(long value)
        => new(value);

    public static NumberValue F(double value)
        => new(value);

    public static ConditionValue B(bool value)
        => ConditionValue.Of(value);

    public static ListValue L(params ScriptValue[] items)
        => ListValue.Of(items);

    public static ListValue Ints(params long[] items)
        => ListValue.Of(items.Select(item => (ScriptValue)new IntegerValue(item)));

    public static ListValue Strings(params string[] items)
        => ListValue.Of(items.Select(item => (ScriptValue)new TextValue(item)));

    public static MapValue M(params (string Key, ScriptValue Value)[] entries)
        => MapValue.Of(entries.Select(entry => new KeyValuePair<string, ScriptValue>(entry.Key, entry.Value)));

    public static DurationValue Ms(double milliseconds)
        => DurationValue.FromNanoseconds(milliseconds * 1_000_000);

    public static DurationValue Sec(double seconds)
        => DurationValue.FromNanoseconds(seconds * 1_000_000_000);

    public static FunctionValue Fn(Func<ScriptValue[], ScriptValue> body)
        => new(new NativeCallable("test", (arguments, _) => ValueTask.FromResult(body([.. arguments.Positional]))));

    public static FunctionValue FnTask(Func<ScriptValue[], CancellationToken, ValueTask<ScriptValue>> body)
        => new(new NativeCallable("test", (arguments, cancellation) => body([.. arguments.Positional], cancellation)));

    public static EnumerationMember Member(EnumerationType type, string name)
        => type.Member(name);

    public static EnumerationMember Kind(string name)
        => BuiltinEnumerations.ErrorKind.Member(name);

    public static void Eq(ScriptValue expected, ScriptValue actual)
        => Assert.True(expected.ValueEquals(actual), $"expected {expected.Describe()} but was {actual.Describe()}");

    public static void Ne(ScriptValue unexpected, ScriptValue actual)
        => Assert.False(unexpected.ValueEquals(actual), $"did not expect {actual.Describe()}");

    public static ScriptException Throws(string kind, Action action)
    {
        ScriptException exception = Assert.Throws<ScriptException>(action);
        Assert.Equal(kind, exception.Error.Kind.Name);
        return exception;
    }

    public static async Task<ScriptException> ThrowsTask(string kind, Func<Task> action)
    {
        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(action);
        Assert.Equal(kind, exception.Error.Kind.Name);
        return exception;
    }
}
