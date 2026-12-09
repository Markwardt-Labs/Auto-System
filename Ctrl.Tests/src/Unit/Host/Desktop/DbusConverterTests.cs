namespace Markwardt.ControlScript.Tests;

public sealed class DbusConverterTests
{
    private readonly DbusConverter converter = new();

    private ScriptValue Map(params (string Key, ScriptValue Value)[] entries)
        => MapValue.Of(entries.Select(entry => new KeyValuePair<string, ScriptValue>(entry.Key, entry.Value)));

    private ScriptValue List(params ScriptValue[] items)
        => ListValue.Of(items);

    [Theory]
    [InlineData("y", 255L)]
    [InlineData("y", 0L)]
    [InlineData("n", -32768L)]
    [InlineData("n", 32767L)]
    [InlineData("q", 65535L)]
    [InlineData("i", -2147483648L)]
    [InlineData("i", 2147483647L)]
    [InlineData("u", 4294967295L)]
    [InlineData("x", long.MinValue)]
    [InlineData("x", long.MaxValue)]
    [InlineData("t", long.MaxValue)]
    [InlineData("t", 0L)]
    public void IntegersConvertToTheDeclaredWidth(string signature, long value)
    {
        DbusValue typed = converter.ToDbus(new IntegerValue(value), signature);
        Assert.Equal(signature, typed.Signature);
        Assert.Equal(value, Convert.ToInt64(typed.Scalar, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("y", 256L)]
    [InlineData("y", -1L)]
    [InlineData("n", 32768L)]
    [InlineData("q", -1L)]
    [InlineData("i", 2147483648L)]
    [InlineData("u", -1L)]
    [InlineData("u", 4294967296L)]
    [InlineData("t", -1L)]
    public void IntegersOutsideTheRangeAreAValueError(string signature, long value)
        => Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => converter.ToDbus(new IntegerValue(value), signature)).Error.Kind.Name);

    [Theory]
    [InlineData("i")]
    [InlineData("u")]
    [InlineData("y")]
    [InlineData("x")]
    public void NonIntegersDoNotFitIntegerTypes(string signature)
    {
        Assert.Throws<ScriptException>(() => converter.ToDbus(new StringValue("1"), signature));
        Assert.Throws<ScriptException>(() => converter.ToDbus(new FloatValue(1.5), signature));
        Assert.Throws<ScriptException>(() => converter.ToDbus(BooleanValue.True, signature));
    }

    [Fact]
    public void BooleansNeedBooleans()
    {
        Assert.Equal(true, converter.ToDbus(BooleanValue.True, "b").Scalar);
        Assert.Throws<ScriptException>(() => converter.ToDbus(new IntegerValue(1), "b"));
        Assert.Throws<ScriptException>(() => converter.ToDbus(new StringValue("true"), "b"));
    }

    [Fact]
    public void DoublesTakeFloatsAndIntegers()
    {
        Assert.Equal(1.5, converter.ToDbus(new FloatValue(1.5), "d").Scalar);
        Assert.Equal(2.0, converter.ToDbus(new IntegerValue(2), "d").Scalar);
        Assert.Throws<ScriptException>(() => converter.ToDbus(new StringValue("1.5"), "d"));
    }

    [Theory]
    [InlineData("s")]
    [InlineData("g")]
    public void StringsConvert(string signature)
        => Assert.Equal("text", converter.ToDbus(new StringValue("text"), signature).Scalar);

    [Fact]
    public void ObjectPathsAreValidated()
    {
        Assert.Equal("/org/x", converter.ToDbus(new StringValue("/org/x"), "o").Scalar);
        Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => converter.ToDbus(new StringValue("org.x"), "o")).Error.Kind.Name);
    }

    [Fact]
    public void StringsDoNotAcceptOtherTypes()
        => Assert.Throws<ScriptException>(() => converter.ToDbus(new IntegerValue(1), "s"));

    [Fact]
    public void ListsBecomeArrays()
    {
        DbusValue array = converter.ToDbus(List(new IntegerValue(1), new IntegerValue(2)), "ai");
        Assert.Equal("ai", array.Signature);
        Assert.Equal([1, 2], array.Items.Select(item => (int)item.Scalar!));
    }

    [Fact]
    public void AnEmptyListIsAnEmptyArray()
        => Assert.Empty(converter.ToDbus(new ListValue(), "as").Items);

    [Fact]
    public void AnArrayElementOfTheWrongTypeIsAValueError()
        => Assert.Throws<ScriptException>(() => converter.ToDbus(List(new StringValue("x")), "ai"));

    [Fact]
    public void ABytesValueBecomesAByteArray()
        => Assert.Equal([1, 2, 3], converter.ToDbus(new BytesValue(new byte[] { 1, 2, 3 }), "ay").Items.Select(item => (int)(byte)item.Scalar!));

    [Fact]
    public void ListsOfIntegersFitByteArrays()
        => Assert.Equal(2, converter.ToDbus(List(new IntegerValue(1), new IntegerValue(2)), "ay").Items.Count);

    [Fact]
    public void ArraysNeedLists()
        => Assert.Throws<ScriptException>(() => converter.ToDbus(new StringValue("x"), "as"));

    [Fact]
    public void MapsBecomeDictionaries()
    {
        DbusValue dictionary = converter.ToDbus(Map(("a", new IntegerValue(1)), ("b", new IntegerValue(2))), "a{si}");
        Assert.Equal("a{si}", dictionary.Signature);
        Assert.Equal(["a", "b"], dictionary.Items.Select(entry => (string)entry.Items[0].Scalar!));
    }

    [Fact]
    public void AnEmptyMapIsAnEmptyDictionary()
        => Assert.Empty(converter.ToDbus(new MapValue(), "a{sv}").Items);

    [Fact]
    public void VariantValuesAreWrappedInPlace()
    {
        DbusValue dictionary = converter.ToDbus(Map(("name", new StringValue("x")), ("count", new IntegerValue(3)), ("on", BooleanValue.True)), "a{sv}");
        Assert.Equal("v", dictionary.Items[0].Items[1].Signature);
        Assert.Equal("s", dictionary.Items[0].Items[1].Items[0].Signature);
        Assert.Equal("i", dictionary.Items[1].Items[1].Items[0].Signature);
        Assert.Equal("b", dictionary.Items[2].Items[1].Items[0].Signature);
    }

    [Fact]
    public void IntegerKeysAreParsedFromTheMapKeys()
    {
        DbusValue dictionary = converter.ToDbus(Map(("5", new StringValue("a"))), "a{us}");
        Assert.Equal(5u, dictionary.Items[0].Items[0].Scalar);
    }

    [Fact]
    public void AKeyThatIsNotANumberIsAValueError()
        => Assert.Throws<ScriptException>(() => converter.ToDbus(Map(("x", new StringValue("a"))), "a{us}"));

    [Fact]
    public void DictionariesNeedMaps()
        => Assert.Throws<ScriptException>(() => converter.ToDbus(List(), "a{sv}"));

    [Fact]
    public void ListsBecomeStructures()
    {
        DbusValue structure = converter.ToDbus(List(new IntegerValue(1), new StringValue("a")), "(is)");
        Assert.Equal("(is)", structure.Signature);
        Assert.Equal(2, structure.Items.Count);
    }

    [Fact]
    public void AStructureNeedsTheExactCount()
        => Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => converter.ToDbus(List(new IntegerValue(1)), "(is)")).Error.Kind.Name);

    [Fact]
    public void UnixFileDescriptorsAreUnsupported()
        => Assert.Equal("UnsupportedError", Assert.Throws<ScriptException>(() => converter.ToDbus(new IntegerValue(1), "h")).Error.Kind.Name);

    [Fact]
    public void ArgumentsAreConvertedOnePerType()
    {
        IReadOnlyList<DbusValue> typed = converter.ToDbus([new StringValue("a"), new IntegerValue(2)], "si");
        Assert.Equal(["s", "i"], typed.Select(value => value.Signature));
    }

    [Fact]
    public void TooFewArgumentsAreAValueError()
        => Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => converter.ToDbus([new StringValue("a")], "si")).Error.Kind.Name);

    [Fact]
    public void TooManyArgumentsAreAValueError()
        => Assert.Throws<ScriptException>(() => converter.ToDbus([new StringValue("a"), new StringValue("b")], "s"));

    [Fact]
    public void NoArgumentsFitAnEmptySignature()
        => Assert.Empty(converter.ToDbus([], string.Empty));

    [Fact]
    public void AMalformedSignatureIsAValueError()
        => Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => converter.ToDbus([new StringValue("a")], "z")).Error.Kind.Name);

    [Fact]
    public void InferringPicksTheNaturalTypes()
    {
        Assert.Equal("s", converter.Infer(new StringValue("a")).Signature);
        Assert.Equal("b", converter.Infer(BooleanValue.False).Signature);
        Assert.Equal("i", converter.Infer(new IntegerValue(5)).Signature);
        Assert.Equal("x", converter.Infer(new IntegerValue(5000000000)).Signature);
        Assert.Equal("d", converter.Infer(new FloatValue(1.5)).Signature);
        Assert.Equal("ay", converter.Infer(new BytesValue(new byte[] { 1 })).Signature);
    }

    [Fact]
    public void InferringAHomogeneousListGivesATypedArray()
        => Assert.Equal("as", converter.Infer(List(new StringValue("a"), new StringValue("b"))).Signature);

    [Fact]
    public void InferringAMixedListGivesAnArrayOfVariants()
        => Assert.Equal("av", converter.Infer(List(new StringValue("a"), new IntegerValue(1))).Signature);

    [Fact]
    public void InferringAnEmptyListGivesAStringArray()
        => Assert.Equal("as", converter.Infer(new ListValue()).Signature);

    [Fact]
    public void InferringAMapGivesAVariantDictionary()
        => Assert.Equal("a{sv}", converter.Infer(Map(("a", new IntegerValue(1)))).Signature);

    [Fact]
    public void InferringNullIsAValueError()
        => Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => converter.Infer(NullValue.Instance)).Error.Kind.Name);

    [Fact]
    public void VariantArgumentsInferTheirType()
    {
        DbusValue variant = converter.ToDbus(new StringValue("a"), "v");
        Assert.Equal("v", variant.Signature);
        Assert.Equal("s", variant.Items[0].Signature);
    }

    [Fact]
    public void BasicValuesConvertToScriptValues()
    {
        Assert.True(((BooleanValue)converter.ToScript(DbusValue.Boolean(true))).Value);
        Assert.Equal(7, ((IntegerValue)converter.ToScript(DbusValue.Byte(7))).Value);
        Assert.Equal(-7, ((IntegerValue)converter.ToScript(DbusValue.Int16(-7))).Value);
        Assert.Equal(7, ((IntegerValue)converter.ToScript(DbusValue.UInt16(7))).Value);
        Assert.Equal(-7, ((IntegerValue)converter.ToScript(DbusValue.Int32(-7))).Value);
        Assert.Equal(4000000000, ((IntegerValue)converter.ToScript(DbusValue.UInt32(4000000000))).Value);
        Assert.Equal(-7, ((IntegerValue)converter.ToScript(DbusValue.Int64(-7))).Value);
        Assert.Equal(7, ((IntegerValue)converter.ToScript(DbusValue.UInt64(7))).Value);
        Assert.Equal(2.5, ((FloatValue)converter.ToScript(DbusValue.Double(2.5))).Value);
        Assert.Equal("t", ((StringValue)converter.ToScript(DbusValue.String("t"))).Text);
        Assert.Equal("/p", ((StringValue)converter.ToScript(DbusValue.ObjectPath("/p"))).Text);
        Assert.Equal("as", ((StringValue)converter.ToScript(DbusValue.TypeSignature("as"))).Text);
    }

    [Fact]
    public void AHugeUnsignedValueBecomesAFloat()
        => Assert.IsType<FloatValue>(converter.ToScript(DbusValue.UInt64(ulong.MaxValue)));

    [Fact]
    public void VariantsAreUnwrapped()
        => Assert.Equal("v", ((StringValue)converter.ToScript(DbusValue.Variant(DbusValue.Variant(DbusValue.String("v"))))).Text);

    [Fact]
    public void ArraysBecomeLists()
    {
        ListValue list = Assert.IsType<ListValue>(converter.ToScript(DbusValue.Array("s", [DbusValue.String("a"), DbusValue.String("b")])));
        Assert.Equal(2, list.Count);
    }

    [Fact]
    public void ByteArraysBecomeListsOfIntegers()
        => Assert.Equal(2, ((IntegerValue)Assert.IsType<ListValue>(converter.ToScript(DbusValue.Array("y", [DbusValue.Byte(1), DbusValue.Byte(2)])))[1]).Value);

    [Fact]
    public void DictionariesBecomeMaps()
    {
        MapValue map = Assert.IsType<MapValue>(converter.ToScript(DbusValue.Dictionary([new("a", DbusValue.Int32(1)), new("b", DbusValue.String("x"))])));
        Assert.Equal(1, ((IntegerValue)map.Get("a")).Value);
        Assert.Equal("x", ((StringValue)map.Get("b")).Text);
    }

    [Fact]
    public void IntegerKeysBecomeTextKeys()
    {
        MapValue map = Assert.IsType<MapValue>(converter.ToScript(DbusValue.Array("{us}", [DbusValue.Entry(DbusValue.UInt32(4), DbusValue.String("x"))])));
        Assert.Equal("x", ((StringValue)map.Get("4")).Text);
    }

    [Fact]
    public void StructuresBecomeLists()
        => Assert.Equal(2, Assert.IsType<ListValue>(converter.ToScript(DbusValue.Struct([DbusValue.Int32(1), DbusValue.String("a")]))).Count);

    [Fact]
    public void EmptyRepliesAreNull()
        => Assert.IsType<NullValue>(converter.ToScript([]));

    [Fact]
    public void SingleRepliesAreTheValueItself()
        => Assert.Equal("a", ((StringValue)converter.ToScript([DbusValue.String("a")])).Text);

    [Fact]
    public void SeveralRepliesBecomeAList()
        => Assert.Equal(2, Assert.IsType<ListValue>(converter.ToScript([DbusValue.String("a"), DbusValue.Int32(2)])).Count);

    [Fact]
    public void NestedVariantsInDictionariesAreUnwrapped()
    {
        MapValue map = Assert.IsType<MapValue>(converter.ToScript(DbusValue.Dictionary([new("list", DbusValue.Array("s", [DbusValue.String("x")]))])));
        Assert.IsType<ListValue>(map.Get("list"));
    }
}
