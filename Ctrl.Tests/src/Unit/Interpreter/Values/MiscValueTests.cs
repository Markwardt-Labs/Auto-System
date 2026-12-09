namespace Markwardt.ControlScript.Tests;

public sealed class MiscValueTests
{
    private sealed class TestHandle : HandleValue
    {
        public override string TypeName => "Process";
    }

    [Fact]
    public void HandlesAreComparedByIdentityAndDescribeTheirType()
    {
        TestHandle first = new();
        TestHandle second = new();
        V.Eq(first, first);
        V.Ne(first, second);
        Assert.Equal("<Process>", first.Describe());
        Assert.Equal(first.GetHashCode(), first.GetHashCode());
        Assert.Equal("[<Process>]", V.L(first).ToText());
    }

    [Fact]
    public void DeclaredTypesAreValuesComparedByIdentity()
    {
        EnumerationType page = new("Page", [new("A", null)]);
        RecordType record = new("Point", [new RecordField { Name = "X", Type = ScriptType.Any }]);
        Assert.Equal("Enumeration", page.TypeName);
        Assert.Equal("Record", record.TypeName);
        Assert.Equal("<Enumeration Page>", page.Describe());
        Assert.Equal("<Record Point>", record.Describe());
        V.Eq(page, page);
        V.Ne(page, new EnumerationType("Page", [new("A", null)]));
        Assert.Equal(page.GetHashCode(), page.GetHashCode());
    }

    [Fact]
    public void CommandsDescribeAsLiteralsAndCompareByText()
    {
        Assert.Equal("`git log -n 5`", new CommandValue("git log -n 5").Describe());
        Assert.Equal("`echo \\`x\\``", new CommandValue("echo `x`").Describe());
        V.Eq(new CommandValue("ls"), new CommandValue("ls"));
        V.Ne(new CommandValue("ls"), new CommandValue("pwd"));
        Assert.Equal("ls", new CommandValue("ls").Text);
    }

    [Fact]
    public void BytesCompareByContentAndDescribeLongDataTruncated()
    {
        V.Eq(new BytesValue(new byte[] { 1, 2 }), new BytesValue(new byte[] { 1, 2 }));
        V.Ne(new BytesValue(new byte[] { 1, 2 }), new BytesValue(new byte[] { 1, 3 }));
        Assert.Equal(new BytesValue(new byte[] { 1, 2 }).GetHashCode(), new BytesValue(new byte[] { 1, 2 }).GetHashCode());
        string description = new BytesValue(new byte[40]).Describe();
        Assert.EndsWith("...)", description, StringComparison.Ordinal);
        Assert.Equal(2, new BytesValue(new byte[] { 1, 2 }).Data.Length);
    }

    [Fact]
    public void FunctionsDescribeTheirName()
    {
        FunctionValue function = new(new NativeCallable("Add", (_, _) => ValueTask.FromResult<ScriptValue>(V.Null)));
        Assert.Equal("<Function Add>", function.Describe());
        FunctionValue same = new(function.Callable);
        V.Eq(function, same);
        Assert.Equal(function.GetHashCode(), same.GetHashCode());
    }

    [Fact]
    public void RangesCountTheirValues()
    {
        Assert.Equal(3, new RangeValue(0, 3, false).Length);
        Assert.Equal(4, new RangeValue(0, 3, true).Length);
        Assert.Equal(0, new RangeValue(3, 0, false).Length);
        Assert.Equal(0, new RangeValue(2, 2, false).Length);
        Assert.Equal(1, new RangeValue(2, 2, true).Length);
        Assert.Equal(4, new RangeValue(0, 10, false, 3).Length);
        Assert.Equal(3, new RangeValue(10, 0, false, -4).Length);
        Assert.Equal(0, new RangeValue(0, 10, false, 0).Length);
        V.Throws("ValueError", () => new RangeValue(0, null, false).Length.ToString(CultureInfo.InvariantCulture));
        V.Throws("ValueError", () => new RangeValue(0, 10, false, 0).Values().ToList());
        V.Eq(new RangeValue(1, 5, false), new RangeValue(1, 5, false));
        V.Ne(new RangeValue(1, 5, false), new RangeValue(1, 5, true));
        Assert.Equal(new RangeValue(1, 5, false).GetHashCode(), new RangeValue(1, 5, false).GetHashCode());
    }

    [Fact]
    public void SetsCompareStructurallyAndSupportMutation()
    {
        SetValue set = SetValue.Of([V.I(1), V.S("a")]);
        Assert.Equal(2, set.Count);
        Assert.True(set.Add(V.I(2)));
        Assert.False(set.Add(V.F(2)));
        Assert.True(set.Remove(V.S("a")));
        Assert.False(set.Remove(V.S("a")));
        V.Ne(set, SetValue.Of([V.I(1)]));
        V.Ne(set, V.Ints(1, 2));
        Assert.Equal(SetValue.Of([V.I(1), V.I(2)]).GetHashCode(), set.GetHashCode());
        set.Clear();
        Assert.Equal(0, set.Count);
    }

    [Fact]
    public void MapsQuoteKeysThatAreNotIdentifiersWhenDescribed()
    {
        Assert.Equal("Map(\"two words\": 1, ok: 2, _x: 3)", V.M(("two words", V.I(1)), ("ok", V.I(2)), ("_x", V.I(3))).Describe());
        Assert.Equal("Map(\"1a\": 1)", V.M(("1a", V.I(1))).Describe());
        MapValue map = V.M(("a", V.I(1)));
        Assert.Equal(map.GetHashCode(), V.M(("a", V.I(2))).GetHashCode());
        V.Ne(map, V.M(("b", V.I(1))));
    }

    [Fact]
    public void ListsExposeTheirMutationHelpers()
    {
        ListValue list = V.Ints(1, 2, 3);
        list.Replace([V.I(9)]);
        V.Eq(V.Ints(9), list);
        Assert.Equal(1, list.Count);
        Assert.Equal(V.Ints(1, 2).GetHashCode(), V.Ints(1, 2).GetHashCode());
        ListValue copy = ListValue.Of(list.Items);
        copy.Add(V.I(1));
        Assert.Equal(1, list.Count);
    }

    [Fact]
    public void StringsConvertBetweenScalarAndUtf16Offsets()
    {
        StringValue text = V.S("a\U0001F600b");
        Assert.Equal(4, text.Text.Length);
        Assert.Equal(1, text.ToOffset(1));
        Assert.Equal(3, text.ToOffset(2));
        Assert.Equal(4, text.ToOffset(3));
        Assert.Equal(1, text.ToScalarIndex(1));
        Assert.Equal(2, text.ToScalarIndex(3));
        Assert.Equal("\U0001F600b", text.Slice(1, 2));
        StringValue plain = V.S("abc");
        Assert.Equal(2, plain.ToOffset(2));
        Assert.Equal(2, plain.ToScalarIndex(2));
        Assert.Equal("\"\\u{1}\"", V.S("\u0001").Describe());
        Assert.Equal("\"\\0\\r\\t\\\\\"", V.S("\0\r\t\\").Describe());
        Assert.Equal(1, V.S("\uD83D").Length);
    }

    [Fact]
    public void PercentsAndFloatsHaveConsistentHashes()
    {
        Assert.Equal(new PercentValue(50).GetHashCode(), new PercentValue(50).GetHashCode());
        Assert.Equal(0.5, new PercentValue(50).Ratio);
        Assert.Equal(V.F(2.5).GetHashCode(), V.F(2.5).GetHashCode());
    }

    [Fact]
    public void ClonerCopiesSetsAndRecordsDeeplyOnRequest()
    {
        RecordType type = new("Box", [new RecordField { Name = "Items", Type = ScriptType.Any }]);
        ListValue inner = V.Ints(1);
        RecordValue record = type.Create([inner], []);
        RecordValue shallow = (RecordValue)Cloner.Clone(record, false);
        RecordValue deep = (RecordValue)Cloner.Clone(record, true);
        inner.Add(V.I(2));
        V.Eq(V.Ints(1, 2), shallow.Get("Items"));
        V.Eq(V.Ints(1), deep.Get("Items"));
        SetValue set = SetValue.Of([V.I(1)]);
        SetValue copy = (SetValue)Cloner.Clone(set, true);
        copy.Add(V.I(2));
        Assert.Equal(1, set.Count);
        ScriptValue immutable = V.S("x");
        Assert.Same(immutable, Cloner.Clone(immutable, true));
    }

    [Fact]
    public void CallArgumentsHelpersBuildPositionalAndCallbackArguments()
    {
        Assert.Empty(CallArguments.Empty.Positional);
        Assert.False(CallArguments.Of(V.I(1)).TrimExcess);
        Assert.True(CallArguments.Callback(V.I(1)).TrimExcess);
        Assert.Single(CallArguments.Of(V.I(1)).Positional);
    }

    [Fact]
    public async Task InvokeCallbackPassesItemsAsCallbackArguments()
    {
        CallArguments? seen = null;
        NativeCallable callable = new("f", (arguments, _) =>
        {
            seen = arguments;
            return ValueTask.FromResult<ScriptValue>(V.Null);
        });
        await callable.InvokeCallback([V.I(1), V.I(2)]);
        Assert.True(seen!.TrimExcess);
        Assert.Equal(2, seen.Positional.Count);
        Assert.Equal("f", callable.Name);
    }

    [Fact]
    public void RecordFieldsKnowWhetherTheyAreRequired()
    {
        Assert.True(new RecordField { Name = "A", Type = ScriptType.Any }.IsRequired);
        Assert.False(new RecordField { Name = "A", Type = ScriptType.Any, Default = () => V.Null }.IsRequired);
    }

    [Fact]
    public void ParameterSignaturesPrintTheirForm()
    {
        Assert.Equal("a", new BuiltinParameter { Name = "a" }.ToSignature());
        Assert.Equal("a = 5", new BuiltinParameter { Name = "a", Default = V.I(5) }.ToSignature());
        Assert.Equal("a?", new BuiltinParameter { Name = "a", IsOptional = true }.ToSignature());
        Assert.Equal("...a", new BuiltinParameter { Name = "a", IsRest = true }.ToSignature());
    }
}
