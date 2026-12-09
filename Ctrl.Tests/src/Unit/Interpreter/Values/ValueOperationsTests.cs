namespace Markwardt.ControlScript.Tests;

public sealed class ValueOperationsTests
{
    private readonly CoreFixture fixture = new();

    private ValueOperations Ops => fixture.Operations;

    [Fact]
    public void IntegerArithmeticStaysInteger()
    {
        V.Eq(V.I(7), Ops.Add(V.I(3), V.I(4)));
        V.Eq(V.I(-1), Ops.Subtract(V.I(3), V.I(4)));
        V.Eq(V.I(12), Ops.Multiply(V.I(3), V.I(4)));
        Assert.IsType<IntegerValue>(Ops.Add(V.I(3), V.I(4)));
    }

    [Fact]
    public void MixedIntegerAndFloatGivesFloat()
    {
        Assert.IsType<FloatValue>(Ops.Add(V.I(1), V.F(2.5)));
        V.Eq(V.F(3.5), Ops.Add(V.I(1), V.F(2.5)));
        V.Eq(V.F(2.0), Ops.Multiply(V.F(0.5), V.I(4)));
    }

    [Fact]
    public void IntegerOverflowThrowsArithmeticError()
    {
        V.Throws("ArithmeticError", () => Ops.Add(V.I(long.MaxValue), V.I(1)));
        V.Throws("ArithmeticError", () => Ops.Subtract(V.I(long.MinValue), V.I(1)));
        V.Throws("ArithmeticError", () => Ops.Multiply(V.I(long.MaxValue), V.I(2)));
        V.Throws("ArithmeticError", () => Ops.Negate(V.I(long.MinValue)));
        V.Throws("ArithmeticError", () => Ops.Power(V.I(10), V.I(30)));
    }

    [Fact]
    public void DivisionAlwaysYieldsFloat()
    {
        Assert.IsType<FloatValue>(Ops.Divide(V.I(4), V.I(2)));
        V.Eq(V.F(3.5), Ops.Divide(V.I(7), V.I(2)));
    }

    [Fact]
    public void DivisionByZeroThrowsArithmeticError()
    {
        V.Throws("ArithmeticError", () => Ops.Divide(V.I(1), V.I(0)));
        V.Throws("ArithmeticError", () => Ops.Divide(V.F(1), V.F(0)));
        V.Throws("ArithmeticError", () => Ops.Remainder(V.I(1), V.I(0)));
        V.Throws("ArithmeticError", () => Ops.Divide(V.Sec(1), V.I(0)));
        V.Throws("ArithmeticError", () => Ops.Divide(V.Sec(1), V.Sec(0)));
    }

    [Theory]
    [InlineData(7, 3, 1)]
    [InlineData(-7, 3, 2)]
    [InlineData(7, -3, -2)]
    [InlineData(-7, -3, -1)]
    [InlineData(6, 3, 0)]
    public void RemainderFollowsTheSignOfTheDivisor(long dividend, long divisor, long expected)
        => V.Eq(V.I(expected), Ops.Remainder(V.I(dividend), V.I(divisor)));

    [Fact]
    public void RemainderWorksOnFloats()
    {
        V.Eq(V.F(1.5), Ops.Remainder(V.F(5.5), V.I(2)));
        V.Eq(V.F(0.5), Ops.Remainder(V.F(-5.5), V.I(2)));
        V.Eq(V.I(0), Ops.Remainder(V.I(long.MinValue), V.I(-1)));
    }

    [Fact]
    public void PowerIsIntegerForNonNegativeIntegerExponents()
    {
        V.Eq(V.I(1024), Ops.Power(V.I(2), V.I(10)));
        Assert.IsType<IntegerValue>(Ops.Power(V.I(2), V.I(10)));
        V.Eq(V.I(-8), Ops.Power(V.I(-2), V.I(3)));
        V.Eq(V.F(0.5), Ops.Power(V.I(2), V.I(-1)));
        V.Eq(V.F(Math.Sqrt(2)), Ops.Power(V.I(2), V.F(0.5)));
    }

    [Fact]
    public void StringsAndListsConcatenate()
    {
        V.Eq(V.S("ab"), Ops.Add(V.S("a"), V.S("b")));
        V.Eq(V.Ints(1, 2, 3), Ops.Add(V.Ints(1), V.Ints(2, 3)));
    }

    [Fact]
    public void MixedStringAndNonStringIsATypeError()
    {
        V.Throws("TypeError", () => Ops.Add(V.S("a"), V.I(1)));
        V.Throws("TypeError", () => Ops.Add(V.I(1), V.S("a")));
        V.Throws("TypeError", () => Ops.Add(V.Ints(1), V.I(1)));
        V.Throws("TypeError", () => Ops.Subtract(V.S("a"), V.S("b")));
        V.Throws("TypeError", () => Ops.Multiply(V.S("a"), V.I(2)));
    }

    [Fact]
    public void DurationsAddSubtractAndScale()
    {
        V.Eq(V.Ms(1500), Ops.Add(V.Sec(1), V.Ms(500)));
        V.Eq(V.Ms(500), Ops.Subtract(V.Sec(1), V.Ms(500)));
        V.Eq(V.Ms(300), Ops.Multiply(V.I(2), V.Ms(150)));
        V.Eq(V.Ms(300), Ops.Multiply(V.Ms(150), V.F(2)));
        V.Eq(V.Ms(250), Ops.Divide(V.Sec(1), V.I(4)));
        V.Eq(V.F(4), Ops.Divide(V.Sec(1), V.Ms(250)));
        V.Eq(new DurationValue(-1_000_000), Ops.Negate(V.Ms(1)));
    }

    [Fact]
    public void DurationsRejectOtherCombinations()
    {
        V.Throws("TypeError", () => Ops.Add(V.Sec(1), V.I(1)));
        V.Throws("TypeError", () => Ops.Multiply(V.Sec(1), V.Sec(1)));
        V.Throws("TypeError", () => Ops.Divide(V.I(1), V.Sec(1)));
        V.Throws("ArithmeticError", () => Ops.Add(new DurationValue(long.MaxValue), new DurationValue(1)));
    }

    [Fact]
    public void PercentsActAsRatios()
    {
        V.Eq(V.F(100), Ops.Multiply(V.I(200), new PercentValue(50)));
        V.Eq(V.F(100), Ops.Multiply(new PercentValue(50), V.I(200)));
        V.Eq(new PercentValue(15), Ops.Add(new PercentValue(10), new PercentValue(5)));
        V.Eq(new PercentValue(5), Ops.Subtract(new PercentValue(10), new PercentValue(5)));
        V.Eq(new PercentValue(25), Ops.Multiply(new PercentValue(50), new PercentValue(50)));
        V.Eq(V.F(2), Ops.Divide(new PercentValue(50), new PercentValue(25)));
        V.Eq(V.F(1.5), Ops.Add(V.I(1), new PercentValue(50)));
        V.Eq(V.Sec(1), Ops.Multiply(V.Sec(2), new PercentValue(50)));
        V.Eq(new PercentValue(-5), Ops.Negate(new PercentValue(5)));
        V.Eq(V.F(0.5), Ops.ToFloat(new PercentValue(50)));
    }

    [Fact]
    public void NegateRejectsOtherTypes()
    {
        V.Throws("TypeError", () => Ops.Negate(V.S("a")));
        V.Eq(V.F(-1.5), Ops.Negate(V.F(1.5)));
    }

    [Fact]
    public void ConditionsAcceptOnlyBooleanAndNull()
    {
        Assert.True(Ops.IsTrue(V.B(true)));
        Assert.False(Ops.IsTrue(V.B(false)));
        Assert.False(Ops.IsTrue(V.Null));
        V.Throws("TypeError", () => Ops.IsTrue(V.I(1)));
        V.Throws("TypeError", () => Ops.IsTrue(V.S("")));
    }

    [Fact]
    public void NumbersCompareByValue()
    {
        Assert.True(Ops.Less(V.I(1), V.F(1.5)));
        Assert.True(Ops.LessOrEqual(V.I(1), V.F(1.0)));
        Assert.True(Ops.Greater(V.F(2.5), V.I(2)));
        Assert.True(Ops.GreaterOrEqual(V.I(2), V.I(2)));
        Assert.False(Ops.Less(V.I(2), V.I(2)));
    }

    [Fact]
    public void NotANumberIsUnordered()
    {
        Assert.Null(Ops.Compare(V.F(double.NaN), V.I(1)));
        Assert.False(Ops.Less(V.F(double.NaN), V.I(1)));
        Assert.False(Ops.GreaterOrEqual(V.F(double.NaN), V.I(1)));
        Assert.Equal(0, Ops.CompareForSort(V.F(double.NaN), V.I(1)));
    }

    [Fact]
    public void StringsCompareByUnicodeScalarOrder()
    {
        Assert.True(Ops.Less(V.S("a"), V.S("b")));
        Assert.True(Ops.Less(V.S("abc"), V.S("abd")));
        Assert.True(Ops.Less(V.S("ab"), V.S("abc")));
        Assert.True(Ops.Less(V.S("～"), V.S("\U0001F600")));
        Assert.True(Ops.Greater(V.S("\U0001F600"), V.S("z")));
    }

    [Fact]
    public void DurationsPercentsAndEnumerationMembersCompare()
    {
        Assert.True(Ops.Less(V.Ms(1), V.Sec(1)));
        Assert.True(Ops.Less(new PercentValue(10), new PercentValue(20)));
        EnumerationType priority = new("Priority", [new("Low", null), new("High", null)]);
        Assert.True(Ops.Less(priority.Member("Low"), priority.Member("High")));
        Assert.True(Ops.GreaterOrEqual(priority.Member("High"), priority.Member("High")));
    }

    [Fact]
    public void ListsCompareElementByElement()
    {
        Assert.True(Ops.Less(V.Ints(1, 2), V.Ints(1, 3)));
        Assert.True(Ops.Less(V.Ints(1, 2), V.Ints(1, 2, 0)));
        Assert.True(Ops.Greater(V.Ints(2), V.Ints(1, 9)));
        Assert.True(Ops.LessOrEqual(V.Ints(), V.Ints()));
    }

    [Fact]
    public void OtherCombinationsCannotBeCompared()
    {
        V.Throws("TypeError", () => Ops.Less(V.I(1), V.S("a")));
        V.Throws("TypeError", () => Ops.Less(V.B(false), V.B(true)));
        V.Throws("TypeError", () => Ops.Less(new ColorValue(0, 0, 0), new ColorValue(1, 1, 1)));
        V.Throws("TypeError", () => Ops.Less(new PercentValue(1), V.F(1)));
        EnumerationType first = new("First", [new("A", null)]);
        EnumerationType second = new("Second", [new("A", null)]);
        V.Throws("TypeError", () => Ops.Less(first.Member("A"), second.Member("A")));
    }

    [Fact]
    public void MembershipWorksForTheContainers()
    {
        Assert.True(Ops.Contains(V.I(2), V.Ints(1, 2)));
        Assert.True(Ops.Contains(V.F(2), V.Ints(1, 2)));
        Assert.False(Ops.Contains(V.S("2"), V.Ints(1, 2)));
        Assert.True(Ops.Contains(V.S("a"), V.M(("a", V.I(1)))));
        Assert.False(Ops.Contains(V.S("b"), V.M(("a", V.I(1)))));
        Assert.True(Ops.Contains(V.S("ell"), V.S("hello")));
        Assert.True(Ops.Contains(V.I(1), SetValue.Of([V.I(1)])));
        Assert.True(Ops.Contains(V.I(3), new RangeValue(1, 5, false)));
        Assert.False(Ops.Contains(V.I(5), new RangeValue(1, 5, false)));
        Assert.True(Ops.Contains(V.I(5), new RangeValue(1, 5, true)));
        Assert.True(Ops.Contains(V.I(255), new BytesValue(new byte[] { 255 })));
        V.Throws("TypeError", () => Ops.Contains(V.I(1), V.S("abc")));
        V.Throws("TypeError", () => Ops.Contains(V.I(1), V.M()));
        V.Throws("TypeError", () => Ops.Contains(V.I(1), V.I(2)));
    }

    [Fact]
    public void OpenRangesContainTheirDirection()
    {
        Assert.True(Ops.Contains(V.I(100), new RangeValue(1, null, false)));
        Assert.False(Ops.Contains(V.I(0), new RangeValue(1, null, false)));
        Assert.True(Ops.Contains(V.I(-5), new RangeValue(null, 9, false)));
        Assert.False(Ops.Contains(V.I(9), new RangeValue(null, 9, false)));
        Assert.True(Ops.Contains(V.I(4), new RangeValue(0, 10, false, 2)));
        Assert.False(Ops.Contains(V.I(5), new RangeValue(0, 10, false, 2)));
        Assert.True(Ops.Contains(V.I(5), new RangeValue(10, 0, false, -1)));
    }

    [Fact]
    public void TypeTestsUseTypeNames()
    {
        Assert.True(Ops.IsType(V.I(1), "Integer"));
        Assert.False(Ops.IsType(V.I(1), "Float"));
        Assert.True(Ops.IsType(V.I(1), "Number"));
        Assert.True(Ops.IsType(V.F(1), "Number"));
        Assert.True(Ops.IsType(V.Null, "Null"));
        Assert.True(Ops.IsType(V.L(), "List"));
        Assert.True(Ops.IsType(V.Fn(_ => V.Null), "Function"));
        Assert.True(Ops.IsType(V.Null, "Any"));
        Assert.True(Ops.IsType(BuiltinEnumerations.Find("Alignment")!.Member("Center"), "Alignment"));
        Assert.False(Ops.IsType(BuiltinEnumerations.Find("Alignment")!.Member("Center"), "Justification"));
        Assert.True(Ops.IsType(BuiltinRecords.TimeParts.Create([V.I(1), V.I(1), V.I(1), V.I(0), V.I(0), V.I(0), V.I(0), BuiltinEnumerations.Weekday.Member("Monday")], []), "TimeParts"));
    }

    [Fact]
    public void RangesAreBuiltFromIntegersOrOpenEnds()
    {
        RangeValue range = Ops.MakeRange(V.I(1), V.I(5), true);
        Assert.Equal(1, range.Start);
        Assert.Equal(5, range.End);
        Assert.True(range.IsInclusive);
        Assert.Null(Ops.MakeRange(V.Null, V.I(3), false).Start);
        V.Throws("TypeError", () => Ops.MakeRange(V.F(1), V.I(3), false));
    }

    [Fact]
    public void ListIndexingSupportsNegativeIndexes()
    {
        ListValue list = V.Ints(10, 20, 30);
        V.Eq(V.I(10), Ops.Index(list, V.I(0)));
        V.Eq(V.I(30), Ops.Index(list, V.I(-1)));
        V.Eq(V.I(10), Ops.Index(list, V.I(-3)));
        V.Throws("IndexError", () => Ops.Index(list, V.I(3)));
        V.Throws("IndexError", () => Ops.Index(list, V.I(-4)));
        V.Throws("TypeError", () => Ops.Index(list, V.S("a")));
    }

    [Fact]
    public void SlicesSupportOpenAndNegativeEnds()
    {
        ListValue list = V.Ints(0, 1, 2, 3, 4);
        V.Eq(V.Ints(1, 2), Ops.Index(list, new RangeValue(1, 3, false)));
        V.Eq(V.Ints(1, 2, 3), Ops.Index(list, new RangeValue(1, 3, true)));
        V.Eq(V.Ints(0, 1), Ops.Index(list, new RangeValue(null, 2, false)));
        V.Eq(V.Ints(2, 3, 4), Ops.Index(list, new RangeValue(2, null, false)));
        V.Eq(V.Ints(0, 1, 2, 3, 4), Ops.Index(list, new RangeValue(null, null, false)));
        V.Eq(V.Ints(3, 4), Ops.Index(list, new RangeValue(-2, null, false)));
        V.Eq(V.Ints(0, 1, 2, 3), Ops.Index(list, new RangeValue(null, -1, false)));
        V.Eq(V.Ints(), Ops.Index(list, new RangeValue(3, 1, false)));
        V.Eq(V.Ints(3, 4), Ops.Index(list, new RangeValue(3, 99, false)));
        V.Throws("ValueError", () => Ops.Index(list, new RangeValue(0, 3, false, 2)));
    }

    [Fact]
    public void StringsIndexAndSliceByScalar()
    {
        StringValue text = V.S("a\U0001F600b");
        Assert.Equal(3, text.Length);
        V.Eq(V.S("\U0001F600"), Ops.Index(text, V.I(1)));
        V.Eq(V.S("b"), Ops.Index(text, V.I(-1)));
        V.Eq(V.S("\U0001F600b"), Ops.Index(text, new RangeValue(1, null, false)));
        V.Eq(V.S("a\U0001F600"), Ops.Index(text, new RangeValue(null, 2, false)));
        V.Throws("IndexError", () => Ops.Index(text, V.I(3)));
    }

    [Fact]
    public void BytesIndexToIntegersAndSlice()
    {
        BytesValue bytes = new(new byte[] { 1, 2, 255 });
        V.Eq(V.I(255), Ops.Index(bytes, V.I(-1)));
        V.Eq(new BytesValue(new byte[] { 2, 255 }), Ops.Index(bytes, new RangeValue(1, null, false)));
        V.Throws("IndexError", () => Ops.Index(bytes, V.I(3)));
    }

    [Fact]
    public void MapIndexingYieldsNullForMissingKeys()
    {
        MapValue map = V.M(("a", V.I(1)));
        V.Eq(V.I(1), Ops.Index(map, V.S("a")));
        V.Eq(V.Null, Ops.Index(map, V.S("missing")));
        V.Throws("TypeError", () => Ops.Index(map, V.I(1)));
        V.Throws("TypeError", () => Ops.Index(V.I(5), V.I(0)));
    }

    [Fact]
    public void IndexAssignmentMutatesListsAndMaps()
    {
        ListValue list = V.Ints(1, 2, 3);
        Ops.SetIndex(list, V.I(-1), V.I(9));
        V.Eq(V.Ints(1, 2, 9), list);
        MapValue map = new();
        Ops.SetIndex(map, V.S("two words"), V.I(2));
        V.Eq(V.I(2), map.Get("two words"));
        V.Throws("IndexError", () => Ops.SetIndex(list, V.I(5), V.I(0)));
        V.Throws("TypeError", () => Ops.SetIndex(V.S("abc"), V.I(0), V.S("x")));
    }

    [Fact]
    public void MapMemberAccessYieldsNullForMissingKeys()
    {
        MapValue map = V.M(("name", V.S("x")));
        V.Eq(V.S("x"), Ops.GetMember(map, "name"));
        V.Eq(V.Null, Ops.GetMember(map, "missing"));
        Ops.SetMember(map, "other", V.I(1));
        V.Eq(V.I(1), map.Get("other"));
    }

    [Fact]
    public void BuiltInPropertiesAndMethodsBeatMapKeys()
    {
        MapValue map = V.M(("Length", V.I(99)));
        V.Eq(V.I(1), Ops.GetMember(map, "Length"));
    }

    [Fact]
    public void ReservedWordsAreFineAsMapMembers()
        => V.Eq(V.I(1), Ops.GetMember(V.M(("from", V.I(1))), "from"));

    [Fact]
    public void UnknownMembersReportTheNearestName()
    {
        ScriptException exception = V.Throws("TypeError", () => Ops.GetMember(V.S("x"), "ToLowerCases"));
        Assert.Contains("ToLowerCase", exception.Message, StringComparison.Ordinal);
        V.Throws("TypeError", () => Ops.GetMember(V.Null, "Length"));
        V.Throws("TypeError", () => Ops.GetMember(V.I(1), "Length"));
    }

    [Fact]
    public async Task MethodsAreFoundOnReceiversAndAsBoundFunctions()
    {
        V.Eq(V.S("ABC"), await Ops.CallMethod(V.S("abc"), "ToUpperCase", CallArguments.Empty));
        FunctionValue bound = (FunctionValue)Ops.GetMember(V.S("abc"), "ToUpperCase");
        V.Eq(V.S("ABC"), await bound.Callable.Invoke(CallArguments.Empty));
        await V.ThrowsTask("TypeError", async () => await Ops.CallMethod(V.S("abc"), "Missing", CallArguments.Empty).AsTask());
    }

    [Fact]
    public async Task FunctionsStoredInMapsCanBeCalledAsMethods()
    {
        MapValue map = V.M(("run", V.Fn(items => V.I(items.Length))));
        V.Eq(V.I(2), await Ops.CallMethod(map, "run", CallArguments.Of(V.I(1), V.I(2))));
    }

    [Fact]
    public async Task CallingARecordTypeConstructsAnInstance()
    {
        RecordType type = new("Point", [new RecordField { Name = "X", Type = ScriptType.FromName("Integer")! }]);
        ScriptValue result = await Ops.Call(type, CallArguments.Of(V.I(3)));
        V.Eq(V.I(3), Ops.GetMember(result, "X"));
        await V.ThrowsTask("TypeError", async () => await Ops.Call(V.I(1), CallArguments.Empty).AsTask());
    }

    [Fact]
    public void ListIterationSeesTheLiveList()
    {
        ListValue list = V.Ints(1, 2);
        List<long> seen = [];
        foreach (ScriptValue item in Ops.Iterate(list))
        {
            seen.Add(((IntegerValue)item).Value);
            if (seen.Count == 1)
            {
                list.Add(V.I(3));
            }
        }

        Assert.Equal([1L, 2L, 3L], seen);
    }

    [Fact]
    public void RangesStringsMapsSetsAndBytesIterate()
    {
        V.Eq(V.Ints(0, 1, 2), ListValue.Of(Ops.Iterate(new RangeValue(0, 3, false))));
        V.Eq(V.Ints(0, 1, 2, 3), ListValue.Of(Ops.Iterate(new RangeValue(0, 3, true))));
        V.Eq(V.Ints(10, 8, 6), ListValue.Of(Ops.Iterate(new RangeValue(10, 5, false, -2))));
        V.Eq(V.Strings("a", "\U0001F600"), ListValue.Of(Ops.Iterate(V.S("a\U0001F600"))));
        V.Eq(V.L(V.L(V.S("a"), V.I(1))), ListValue.Of(Ops.Iterate(V.M(("a", V.I(1))))));
        V.Eq(V.Ints(1, 2), ListValue.Of(Ops.Iterate(SetValue.Of([V.I(1), V.I(2)]))));
        V.Eq(V.Ints(1, 2), ListValue.Of(Ops.Iterate(new BytesValue(new byte[] { 1, 2 }))));
        V.Throws("ValueError", () => Ops.Iterate(new RangeValue(1, null, false)).ToList());
        V.Throws("TypeError", () => Ops.Iterate(V.I(1)));
    }

    [Fact]
    public void ModifyingAMapWhileIteratingUsesASnapshot()
    {
        MapValue map = V.M(("a", V.I(1)), ("b", V.I(2)));
        int count = 0;
        foreach (ScriptValue entry in Ops.Iterate(map))
        {
            map.Set("c" + count, V.I(0));
            count++;
        }

        Assert.Equal(2, count);
    }

    [Fact]
    public void MapSpreadYieldsEntriesAndRecordFields()
    {
        Assert.Equal(["a", "b"], Ops.SpreadMap(V.M(("a", V.I(1)), ("b", V.I(2)))).Select(pair => pair.Key));
        RecordType type = new("Point", [new RecordField { Name = "X", Type = ScriptType.Any }]);
        Assert.Equal(["X"], Ops.SpreadMap(type.Create([V.I(1)], [])).Select(pair => pair.Key));
        V.Throws("TypeError", () => Ops.SpreadMap(V.I(1)));
    }

    [Fact]
    public void ListDestructuringBindsNullForMissingElements()
    {
        (IReadOnlyList<ScriptValue> items, ListValue remaining) = Ops.DestructureList(V.Ints(1), 2, false);
        V.Eq(V.I(1), items[0]);
        V.Eq(V.Null, items[1]);
        Assert.Equal(0, remaining.Count);
        (IReadOnlyList<ScriptValue> head, ListValue tail) = Ops.DestructureList(V.Ints(1, 2, 3, 4), 1, true);
        V.Eq(V.I(1), head[0]);
        V.Eq(V.Ints(2, 3, 4), tail);
        V.Throws("TypeError", () => Ops.DestructureList(V.I(1), 1, false));
    }

    [Fact]
    public void MapDestructuringBindsKeysAndTheRest()
    {
        (IReadOnlyList<ScriptValue> values, MapValue remaining) = Ops.DestructureMap(V.M(("x", V.I(1)), ("y", V.I(2)), ("z", V.I(3))), ["x", "missing"]);
        V.Eq(V.I(1), values[0]);
        V.Eq(V.Null, values[1]);
        V.Eq(V.M(("y", V.I(2)), ("z", V.I(3))), remaining);
        V.Throws("TypeError", () => Ops.DestructureMap(V.I(1), ["x"]));
    }

    [Theory]
    [InlineData("42", 42)]
    [InlineData(" -7 ", -7)]
    [InlineData("+5", 5)]
    public void ToIntegerParsesTextInvariantly(string text, long expected)
        => V.Eq(V.I(expected), Ops.ToInteger(V.S(text)));

    [Fact]
    public void ToIntegerTruncatesFloatsAndConvertsBooleans()
    {
        V.Eq(V.I(3), Ops.ToInteger(V.F(3.9)));
        V.Eq(V.I(-3), Ops.ToInteger(V.F(-3.9)));
        V.Eq(V.I(1), Ops.ToInteger(V.B(true)));
        V.Eq(V.I(0), Ops.ToInteger(V.B(false)));
        V.Eq(V.I(5), Ops.ToInteger(V.I(5)));
    }

    [Fact]
    public void ToIntegerThrowsValueErrorUnlessAFallbackIsGiven()
    {
        V.Throws("ValueError", () => Ops.ToInteger(V.S("abc")));
        V.Throws("ValueError", () => Ops.ToInteger(V.S("1.5")));
        V.Throws("ValueError", () => Ops.ToInteger(V.F(double.NaN)));
        V.Throws("ValueError", () => Ops.ToInteger(V.Null));
        V.Eq(V.I(-1), Ops.ToInteger(V.S("abc"), V.I(-1)));
        V.Eq(V.Null, Ops.ToInteger(V.S("abc"), V.Null));
    }

    [Fact]
    public void ToFloatReadsTheInvariantCultureAndRejectsNotANumberText()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            V.Eq(V.F(12.5), Ops.ToFloat(V.S("12.5")));
            V.Throws("ValueError", () => Ops.ToFloat(V.S("12,5")));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }

        V.Throws("ValueError", () => Ops.ToFloat(V.S("NaN")));
        V.Throws("ValueError", () => Ops.ToFloat(V.S("Infinity")));
        V.Throws("ValueError", () => Ops.ToFloat(V.S("1e999")));
        V.Eq(V.Null, Ops.ToFloat(V.S("NaN"), V.Null));
        V.Eq(V.F(2), Ops.ToFloat(V.I(2)));
        V.Eq(V.F(2e3), Ops.ToFloat(V.S("2e3")));
    }

    [Fact]
    public void JsonCompatibilityFindsFunctionsHandlesAndCycles()
    {
        Assert.Null(Ops.FindJsonProblem(V.M(("a", V.Ints(1, 2)), ("b", new ColorValue(1, 2, 3)), ("c", V.Ms(5)))));
        Assert.NotNull(Ops.FindJsonProblem(V.L(V.Fn(_ => V.Null))));
        Assert.NotNull(Ops.FindJsonProblem(SetValue.Of([V.I(1)])));
        ListValue cyclic = new();
        cyclic.Add(cyclic);
        Assert.Equal("a cyclic value", Ops.FindJsonProblem(cyclic));
        ListValue shared = V.Ints(1);
        Assert.Null(Ops.FindJsonProblem(V.L(shared, shared)));
        V.Throws("TypeError", () => Ops.CopyJsonCompatible(cyclic));
    }

    [Fact]
    public void CopyingJsonCompatibleValuesIsDeep()
    {
        ListValue inner = V.Ints(1);
        MapValue source = V.M(("list", inner));
        MapValue copy = (MapValue)Ops.CopyJsonCompatible(source);
        inner.Add(V.I(2));
        V.Eq(V.Ints(1), copy.Get("list"));
        Assert.NotSame(source, copy);
    }

    [Fact]
    public void DeeplyNestedEqualityDoesNotOverflowTheStack()
    {
        ListValue first = new();
        ListValue second = new();
        ListValue a = first;
        ListValue b = second;
        for (int index = 0; index < 200_000; index++)
        {
            ListValue nextA = new();
            ListValue nextB = new();
            a.Add(nextA);
            b.Add(nextB);
            a = nextA;
            b = nextB;
        }

        V.Throws("StackError", () => first.ValueEquals(second));
    }
}
