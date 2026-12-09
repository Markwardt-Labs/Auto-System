namespace Markwardt.ControlScript.Tests;

public sealed class ScriptExceptionTests
{
    [Fact]
    public void EveryBuiltInKindHasAFactoryWithTheMatchingKind()
    {
        (string Kind, Func<string, ScriptValue?, ScriptException> Create)[] factories =
        [
            ("TypeError", ScriptException.TypeError),
            ("ValueError", ScriptException.ValueError),
            ("IndexError", ScriptException.IndexError),
            ("ReferenceError", ScriptException.ReferenceError),
            ("ArithmeticError", ScriptException.ArithmeticError),
            ("MatchError", ScriptException.MatchError),
            ("StackError", ScriptException.StackError),
            ("CycleError", ScriptException.CycleError),
            ("ParseError", ScriptException.ParseError),
            ("InputOutputError", ScriptException.InputOutputError),
            ("ProcessError", ScriptException.ProcessError),
            ("PermissionError", ScriptException.PermissionError),
            ("TimeoutError", ScriptException.TimeoutError),
            ("CancelledError", ScriptException.CancelledError),
            ("NetworkError", ScriptException.NetworkError),
            ("DatabaseError", ScriptException.DatabaseError),
            ("UnsupportedError", ScriptException.UnsupportedError),
            ("NotFoundError", ScriptException.NotFoundError),
            ("AssertionError", ScriptException.AssertionError),
            ("UserError", ScriptException.UserError),
        ];
        Assert.Equal(BuiltinEnumerations.ErrorKind.Members.Count, factories.Length);
        foreach ((string kind, Func<string, ScriptValue?, ScriptException> create) in factories)
        {
            ScriptException exception = create("message", V.I(1));
            Assert.Equal(kind, exception.Error.Kind.Name);
            Assert.Equal("message", exception.Message);
            V.Eq(V.I(1), exception.Error.Data);
        }
    }

    [Fact]
    public void ErrorsCanHaveScriptDefinedKinds()
    {
        EnumerationType custom = new("SettingsProblem", [new("MissingKey", null)]);
        ScriptException exception = ScriptException.Of(custom.Member("MissingKey"), "Missing key", V.M(("key", V.S("Theme"))));
        Assert.Same(custom.Member("MissingKey"), exception.Error.Kind);
        Assert.Equal("MissingKey: Missing key", exception.Error.ToText());
        Assert.Equal("Error(SettingsProblem.MissingKey, \"Missing key\", Map(key: \"Theme\"))", exception.Error.Describe());
    }

    [Fact]
    public void ThrownNonErrorValuesBecomeUserErrorsCarryingTheValue()
    {
        ScriptException text = ScriptException.FromThrown(V.S("Plain text"));
        Assert.Equal("UserError", text.Error.Kind.Name);
        Assert.Equal("Plain text", text.Message);
        V.Eq(V.S("Plain text"), text.Error.Data);
        ScriptException list = ScriptException.FromThrown(V.Ints(1));
        V.Eq(V.Ints(1), list.Error.Data);
        ErrorValue error = new(V.Kind("NotFoundError"), "gone");
        Assert.Same(error, ScriptException.FromThrown(error).Error);
    }

    [Fact]
    public void StackTraceFramesCanBeAddedWhenThrown()
    {
        ScriptException exception = ScriptException.ValueError("x");
        exception.Error.StackTrace.Add(V.S("Main (a.ctrl:3)"));
        V.Eq(V.Strings("Main (a.ctrl:3)"), exception.Error.StackTrace);
        V.Throws("ValueError", () => ScriptException.Of("Nope", "x"));
    }
}
