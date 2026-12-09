namespace Markwardt.ControlScript.Tests;

public sealed class ValueCopierTests
{
    private readonly IValueCopier copier = new ValueCopier();

    [Theory]
    [InlineData("null")]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("0")]
    [InlineData("-42")]
    [InlineData("2.5")]
    public void ScalarsPassThrough(string literal)
    {
        ScriptValue value = literal switch
        {
            "null" => NullValue.Instance,
            "true" => BooleanValue.True,
            "false" => BooleanValue.False,
            _ when literal.Contains('.', StringComparison.Ordinal) => new FloatValue(double.Parse(literal, CultureInfo.InvariantCulture)),
            _ => new IntegerValue(long.Parse(literal, CultureInfo.InvariantCulture)),
        };
        Assert.Same(value, copier.Copy(value));
    }

    [Fact]
    public void StringsPassThrough()
    {
        StringValue text = new("hi");
        Assert.Same(text, copier.Copy(text));
    }

    [Fact]
    public void ListsAreCopiedDeeply()
    {
        ListValue inner = ListValue.Of([new IntegerValue(1)]);
        ListValue outer = ListValue.Of([inner, new StringValue("x")]);
        ListValue copy = (ListValue)copier.Copy(outer);
        Assert.NotSame(outer, copy);
        Assert.NotSame(inner, copy.Items[0]);
        Assert.Equal("[[1], \"x\"]", copy.Describe());
        inner.Items.Add(new IntegerValue(2));
        Assert.Equal("[[1], \"x\"]", copy.Describe());
    }

    [Fact]
    public void MapsAreCopiedDeeply()
    {
        MapValue source = MapValue.Of([new("a", ListValue.Of([new IntegerValue(1)])), new("b", new StringValue("x"))]);
        MapValue copy = (MapValue)copier.Copy(source);
        Assert.NotSame(source, copy);
        Assert.Equal(source.Describe(), copy.Describe());
        ((ListValue)source.Get("a")).Items.Add(new IntegerValue(2));
        Assert.Equal("[1]", copy.Get("a").Describe());
    }

    [Fact]
    public void SetsBecomeLists()
        => Assert.Equal("List", copier.Copy(SetValue.Of([new IntegerValue(1)])).TypeName);

    [Fact]
    public void RecordsBecomeMapsOfTheirFields()
    {
        RecordType type = new("Point", [new RecordField { Name = "X", Type = ScriptType.FromName("Integer")! }, new RecordField { Name = "Y", Type = ScriptType.FromName("Integer")! }]);
        ScriptValue copy = copier.Copy(new RecordValue(type, [new IntegerValue(1), new IntegerValue(2)]));
        Assert.Equal("Map(X: 1, Y: 2)", copy.Describe());
    }

    [Fact]
    public void EnumerationMembersBecomeTheirNames()
        => Assert.Equal("\"Running\"", copier.Copy(BuiltinEnumerations.ErrorKind.Member("TypeError")).Describe().Replace("TypeError", "Running", StringComparison.Ordinal));

    [Fact]
    public void DurationsBecomeMilliseconds()
        => Assert.Equal("1500", copier.Copy(DurationValue.FromTimeSpan(TimeSpan.FromMilliseconds(1500))).Describe());

    [Fact]
    public void FunctionsCannotCross()
    {
        ScriptException failure = Assert.Throws<ScriptException>(() => copier.Copy(new FunctionValue(new NativeCallable("f", (_, _) => ValueTask.FromResult<ScriptValue>(NullValue.Instance)))));
        Assert.Equal("TypeError", failure.Error.Kind.Name);
    }

    [Fact]
    public void HandlesCannotCross()
        => Assert.Equal("TypeError", Assert.Throws<ScriptException>(() => copier.Copy(new PlaceholderHandle("Window"))).Error.Kind.Name);

    [Fact]
    public void ACycleCannotCross()
    {
        ListValue list = ListValue.Of([]);
        list.Items.Add(list);
        ScriptException failure = Assert.Throws<ScriptException>(() => copier.Copy(list));
        Assert.Contains("cyclic", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASharedValueThatIsNotACycleIsFine()
    {
        ListValue shared = ListValue.Of([new IntegerValue(1)]);
        ListValue outer = ListValue.Of([shared, shared]);
        Assert.Equal("[[1], [1]]", copier.Copy(outer).Describe());
    }

    [Fact]
    public void AFunctionNestedInAMapCannotCross()
        => Assert.Throws<ScriptException>(() => copier.Copy(MapValue.Of([new("f", new FunctionValue(new NativeCallable("f", (_, _) => ValueTask.FromResult<ScriptValue>(NullValue.Instance))))])));

    [Fact]
    public void ErrorsCannotCross()
        => Assert.Throws<ScriptException>(() => copier.Copy(new ErrorValue(BuiltinEnumerations.ErrorKind.Member("UserError"), "x")));
}
