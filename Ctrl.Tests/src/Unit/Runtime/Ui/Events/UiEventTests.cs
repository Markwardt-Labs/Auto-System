namespace Markwardt.ControlScript.Tests;

public sealed class UiEventTests
{
    private UiEvent Create(params (string Name, ScriptValue Value)[] fields)
        => new("Click", [.. fields.Select(field => new KeyValuePair<string, ScriptValue>(field.Name, field.Value))]);

    [Fact]
    public void NameAndTypeNameDescribeTheEvent()
    {
        UiEvent subject = Create();

        Assert.Equal("Click", subject.Name);
        Assert.Equal("Event", subject.TypeName);
    }

    [Fact]
    public void FieldsAreReadByName()
    {
        UiEvent subject = Create(("X", new IntegerValue(5)), ("Y", new IntegerValue(7)));

        Assert.Equal(5, ((IntegerValue)subject.GetMember("X")).Value);
        Assert.Equal(7, ((IntegerValue)subject.GetMember("Y")).Value);
    }

    [Fact]
    public void UnknownMemberThrowsATypeErrorWithSuggestions()
    {
        UiEvent subject = Create(("Value", new StringValue("a")));

        ScriptException exception = Assert.Throws<ScriptException>(() => subject.GetMember("Valeu"));
        Assert.Equal("TypeError", exception.Error.Kind.Name);
        Assert.Contains("Value", exception.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StopPropagationMarksTheEventStopped()
    {
        UiEvent subject = Create();
        Assert.False(subject.IsStopped);

        await ((FunctionValue)subject.GetMember("StopPropagation")).Callable.Invoke(CallArguments.Empty);

        Assert.True(subject.IsStopped);
    }

    [Fact]
    public async Task CancelMarksTheEventCancelled()
    {
        UiEvent subject = Create();
        Assert.False(subject.IsCancelled);

        await ((FunctionValue)subject.GetMember("Cancel")).Callable.Invoke(CallArguments.Empty);

        Assert.True(subject.IsCancelled);
        Assert.False(subject.IsStopped);
    }

    [Fact]
    public void AFieldNamedLikeAMethodWinsOverTheMethod()
    {
        UiEvent subject = Create(("Cancel", new StringValue("field")));

        Assert.Equal("field", ((StringValue)subject.GetMember("Cancel")).Text);
    }

    [Fact]
    public void ALoneEventParameterTakesTheWholeEvent()
    {
        UiEvent subject = Create(("X", new IntegerValue(1)));

        CallArguments arguments = subject.ArgumentsFor(["event"]);

        Assert.Same(subject, arguments.Positional[0]);
    }

    [Fact]
    public void ParametersTakeTheFieldWithTheSameNameIgnoringCase()
    {
        UiEvent subject = Create(("Value", new StringValue("typed")), ("Checked", BooleanValue.True));

        CallArguments arguments = subject.ArgumentsFor(["value", "checked"]);

        Assert.Equal("typed", ((StringValue)arguments.Positional[0]).Text);
        Assert.True(((BooleanValue)arguments.Positional[1]).Value);
    }

    [Fact]
    public void ParametersWithOtherNamesTakeTheFieldAtTheirPosition()
    {
        UiEvent subject = Create(("ColumnIndex", new IntegerValue(2)), ("Direction", new StringValue("Ascending")));

        CallArguments arguments = subject.ArgumentsFor(["column", "direction"]);

        Assert.Equal(2, ((IntegerValue)arguments.Positional[0]).Value);
        Assert.Equal("Ascending", ((StringValue)arguments.Positional[1]).Text);
    }

    [Fact]
    public void MissingFieldsBecomeNull()
    {
        UiEvent subject = Create();

        CallArguments arguments = subject.ArgumentsFor(["a", "b"]);

        Assert.All(arguments.Positional, value => Assert.IsType<NullValue>(value));
    }

    [Fact]
    public void ArgumentsMayBeTrimmedForHandlersThatTakeFewerParameters()
    {
        UiEvent subject = Create(("X", new IntegerValue(1)));

        Assert.Empty(subject.ArgumentsFor([]).Positional);
    }

    [Fact]
    public void ReplaceSwapsThePayload()
    {
        UiEvent subject = Create(("Value", NullValue.Instance));

        subject.Replace([new KeyValuePair<string, ScriptValue>("Value", new StringValue("late"))]);

        Assert.Equal("late", ((StringValue)subject.GetMember("Value")).Text);
        Assert.Single(subject.Fields);
    }

    [Fact]
    public void EventsCompareByIdentity()
    {
        UiEvent first = Create();
        UiEvent second = Create();

        Assert.False(first.ValueEquals(second));
        Assert.True(first.ValueEquals(first));
    }
}
