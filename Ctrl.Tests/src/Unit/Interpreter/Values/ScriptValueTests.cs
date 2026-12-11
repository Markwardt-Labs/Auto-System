namespace Markwardt.ControlScript.Tests;

public sealed class ScriptValueTests
{
    [Fact]
    public void NumbersAreEqualByValue()
    {
        V.Eq(V.I(1), V.F(1.0));
        V.Eq(V.F(2.0), V.I(2));
        V.Ne(V.I(1), V.F(1.5));
        V.Eq(V.I(1).GetHashCode(), V.F(1.0).GetHashCode());
    }

    [Fact]
    public void LargeIntegersAreNotEqualToTheNearestFloat()
        => V.Ne(V.I(9007199254740993), V.F(9007199254740992.0));

    [Fact]
    public void NotANumberIsNotEqualToItself()
        => Assert.False(V.F(double.NaN).ValueEquals(V.F(double.NaN)));

    [Fact]
    public void ValuesOfDifferentTypesAreUnequal()
    {
        V.Ne(V.S("1"), V.I(1));
        V.Ne(V.B(true), V.I(1));
        V.Ne(V.Null, V.B(false));
        V.Ne(new PercentValue(50), V.F(0.5));
    }

    [Fact]
    public void ListsAndMapsAreStructural()
    {
        V.Eq(V.L(V.I(1), V.L(V.S("a"))), V.L(V.F(1), V.L(V.S("a"))));
        V.Ne(V.Ints(1, 2), V.Ints(1, 2, 3));
        V.Eq(V.M(("a", V.I(1)), ("b", V.I(2))), V.M(("b", V.I(2)), ("a", V.I(1))));
        V.Ne(V.M(("a", V.I(1))), V.M(("a", V.I(2))));
    }

    [Fact]
    public void SetsAreEqualRegardlessOfOrder()
        => V.Eq(SetValue.Of([V.I(1), V.I(2)]), SetValue.Of([V.I(2), V.I(1)]));

    [Fact]
    public void FunctionsAndErrorsAreComparedByIdentity()
    {
        FunctionValue first = V.Fn(_ => V.Null);
        FunctionValue second = V.Fn(_ => V.Null);
        V.Eq(first, first);
        V.Ne(first, second);
        ErrorValue error = new(V.Kind("TypeError"), "x");
        V.Ne(error, new ErrorValue(V.Kind("TypeError"), "x"));
    }

    [Fact]
    public void ToTextGivesStringsRawAndContainersAsDump()
    {
        Assert.Equal("hello", V.S("hello").ToText());
        Assert.Equal("[\"a\", 1, null, true]", V.L(V.S("a"), V.I(1), V.Null, V.B(true)).ToText());
        Assert.Equal("Map(name: \"x\", count: 2)", V.M(("name", V.S("x")), ("count", V.I(2))).ToText());
    }

    [Theory]
    [InlineData(1.0, "1.0")]
    [InlineData(2.5, "2.5")]
    [InlineData(-0.0, "-0.0")]
    [InlineData(1e21, "1E+21")]
    [InlineData(double.NaN, "NaN")]
    [InlineData(double.PositiveInfinity, "Infinity")]
    [InlineData(double.NegativeInfinity, "-Infinity")]
    public void FloatsPrintInShortestRoundTripForm(double value, string expected)
        => Assert.Equal(expected, V.F(value).ToText());

    [Fact]
    public void FloatsRoundTrip()
    {
        double value = 0.1 + 0.2;
        Assert.Equal(value, double.Parse(V.F(value).ToText(), CultureInfo.InvariantCulture));
    }

    [Fact]
    public void StringsAreQuotedWithEscapesInDescriptions()
        => Assert.Equal("\"a\\\"b\\n\\{x\\}\"", V.S("a\"b\n{x}").Describe());

    [Fact]
    public void EnumerationMembersPrintNameAndQualifiedForm()
    {
        EnumerationMember member = V.Member(BuiltinEnumerations.Find("Alignment")!, "Center");
        Assert.Equal("Center", member.ToText());
        Assert.Equal("Alignment.Center", member.Describe());
        Assert.Equal("[Alignment.Center]", V.L(member).ToText());
    }

    [Fact]
    public void DurationsPercentsAndColorsDescribeAsLiterals()
    {
        Assert.Equal("250Milliseconds", V.Ms(250).Describe());
        Assert.Equal("1Second", V.Sec(1).Describe());
        Assert.Equal("1500Milliseconds", V.Sec(1.5).Describe());
        Assert.Equal("2Minutes", V.Sec(120).Describe());
        Assert.Equal("1Hour", V.Sec(3600).Describe());
        Assert.Equal("3Days", V.Sec(3 * 86400).Describe());
        Assert.Equal("0Seconds", new DurationValue(0).Describe());
        Assert.Equal("50%", new PercentValue(50).Describe());
        Assert.Equal("12.5%", new PercentValue(12.5).Describe());
        Assert.Equal("#ff8000", new ColorValue(255, 128, 0).Describe());
        Assert.Equal("#ff800080", new ColorValue(255, 128, 0, 128).Describe());
    }

    [Fact]
    public void RangesBytesSetsAndCommandsDescribe()
    {
        Assert.Equal("1..5", new RangeValue(1, 5, false).Describe());
        Assert.Equal("1..=5", new RangeValue(1, 5, true).Describe());
        Assert.Equal("Range(0, 10, 2)", new RangeValue(0, 10, false, 2).Describe());
        Assert.Equal("Bytes(0aff)", new BytesValue(new byte[] { 10, 255 }).Describe());
        Assert.Equal("Set([1, 2])", SetValue.Of([V.I(1), V.I(2), V.I(1)]).Describe());
        Assert.Equal("`git log`", new CommandValue("git log").Describe());
        Assert.Equal("Error(ErrorKind.TypeError, \"bad\")", new ErrorValue(V.Kind("TypeError"), "bad").Describe());
    }

    [Fact]
    public void CyclicListsDescribeWithoutOverflowing()
    {
        ListValue list = new();
        list.Add(list);
        Assert.Equal("[<cycle>]", list.Describe());
        Assert.Contains("<cycle>", list.Dump());
    }

    [Fact]
    public void DumpKeepsShortFlatContainersOnOneLine()
    {
        Assert.Equal("[1, 2, 3]", V.Ints(1, 2, 3).Dump());
        Assert.Equal("[]", new ListValue().Dump());
        Assert.Equal("Map()", new MapValue().Dump());
    }

    [Fact]
    public void DumpBreaksNestedContainersOverLines()
    {
        ScriptValue value = V.M(("items", V.Ints(1, 2)), ("name", V.S("x")));
        Assert.Equal("Map(\n  items: [1, 2],\n  name: \"x\"\n)", value.Dump());
    }

    [Fact]
    public void DumpBreaksLongContainers()
    {
        ListValue list = V.Strings(Enumerable.Range(0, 20).Select(index => $"item number {index}").ToArray());
        string dump = list.Dump();
        Assert.StartsWith("[\n  \"item number 0\",\n", dump);
        Assert.EndsWith("\n]", dump);
    }

    [Fact]
    public void TypeNamesFollowTheSpecification()
    {
        Assert.Equal("Null", V.Null.TypeName);
        Assert.Equal("Condition", V.B(true).TypeName);
        Assert.Equal("Integer", V.I(1).TypeName);
        Assert.Equal("Number", V.F(1).TypeName);
        Assert.Equal("Text", V.S("").TypeName);
        Assert.Equal("Color", new ColorValue(0, 0, 0).TypeName);
        Assert.Equal("Duration", V.Ms(1).TypeName);
        Assert.Equal("Percent", new PercentValue(1).TypeName);
        Assert.Equal("List", new ListValue().TypeName);
        Assert.Equal("Map", new MapValue().TypeName);
        Assert.Equal("Range", new RangeValue(0, 1, false).TypeName);
        Assert.Equal("Bytes", new BytesValue(ReadOnlySpan<byte>.Empty).TypeName);
        Assert.Equal("Set", new SetValue().TypeName);
        Assert.Equal("Command", new CommandValue("x").TypeName);
        Assert.Equal("Error", new ErrorValue(V.Kind("UserError"), "x").TypeName);
        Assert.Equal("Function", V.Fn(_ => V.Null).TypeName);
    }

    [Fact]
    public void ImplicitConversionsCreateValues()
    {
        ScriptValue integer = 5;
        ScriptValue number = 2.5;
        ScriptValue flag = true;
        ScriptValue text = "x";
        ScriptValue missing = (string?)null;
        V.Eq(V.I(5), integer);
        V.Eq(V.F(2.5), number);
        Assert.Same(ConditionValue.True, flag);
        V.Eq(V.S("x"), text);
        Assert.Same(NullValue.Instance, missing);
    }

    [Fact]
    public void MutableValuesRaiseChanged()
    {
        ListValue list = new();
        MapValue map = new();
        SetValue set = new();
        int changes = 0;
        list.Changed += _ => changes++;
        map.Changed += _ => changes++;
        set.Changed += _ => changes++;
        list.Add(V.I(1));
        list.Insert(0, V.I(0));
        list[0] = V.I(5);
        list.RemoveAt(0);
        list.Clear();
        map.Set("a", V.I(1));
        map.Remove("a");
        set.Add(V.I(1));
        set.Add(V.I(1));
        set.Remove(V.I(1));
        Assert.Equal(9, changes);
    }
}
