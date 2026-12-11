namespace Markwardt.ControlScript.Tests;

public sealed class ScriptTypeTests
{
    private ScriptType Named(string name)
        => ScriptType.FromName(name)!;

    [Theory]
    [InlineData("Integer", true)]
    [InlineData("Number", false)]
    [InlineData("Text", false)]
    [InlineData("Any", true)]
    public void IntegersMatchTheirTypes(string type, bool expected)
        => Assert.Equal(expected, Named(type).Matches(V.I(1)));

    [Fact]
    public void UnknownNamesAreNotBuiltInTypes()
    {
        Assert.Null(ScriptType.FromName("Window"));
        Assert.Null(ScriptType.FromName("integer"));
    }

    [Fact]
    public void NullableAndUnionTypesMatchTheirAlternatives()
    {
        ScriptType nullable = ScriptType.NullableOf(Named("Text"));
        Assert.True(nullable.Matches(V.Null));
        Assert.True(nullable.Matches(V.S("a")));
        Assert.False(nullable.Matches(V.I(1)));
        ScriptType union = ScriptType.UnionOf([Named("Integer"), Named("Text")]);
        Assert.True(union.Matches(V.I(1)));
        Assert.True(union.Matches(V.S("a")));
        Assert.False(union.Matches(V.Null));
        Assert.Equal("Text?", nullable.Describe());
        Assert.Equal("Integer | Text", union.Describe());
    }

    [Fact]
    public void GenericListsAndMapsCheckTheirElements()
    {
        ScriptType list = ScriptType.ListOf(Named("Integer"));
        Assert.True(list.Matches(V.Ints(1, 2)));
        Assert.False(list.Matches(V.L(V.I(1), V.S("a"))));
        Assert.True(Named("List").Matches(V.L(V.S("a"))));
        ScriptType map = ScriptType.MapOf(Named("Text"));
        Assert.True(map.Matches(V.M(("a", V.S("x")))));
        Assert.False(map.Matches(V.M(("a", V.I(1)))));
        Assert.Equal("List<Integer>", list.Describe());
        Assert.Equal("Map<Text>", map.Describe());
    }

    [Fact]
    public void EnumerationRecordAndHandleTypesMatchTheirValues()
    {
        EnumerationType page = new("Page", [new("A", null)]);
        Assert.True(ScriptType.ForEnumeration(page).Matches(page.Member("A")));
        Assert.False(ScriptType.ForEnumeration(page).Matches(V.S("A")));
        RecordType record = new("Point", [new RecordField { Name = "X", Type = ScriptType.Any }]);
        Assert.True(ScriptType.ForRecord("Point", () => record).Matches(record.Create([V.I(1)], [])));
        Assert.False(ScriptType.ForRecord("Point", () => record).Matches(V.M()));
        Assert.True(ScriptType.ForHandle("Window").Matches(new TestHandle("Window")));
        Assert.False(ScriptType.ForHandle("Window").Matches(new TestHandle("Process")));
    }

    [Fact]
    public void AnnotationCoercionConvertsIntegersToFloatsOnly()
    {
        Assert.IsType<NumberValue>(Named("Number").Coerce(V.I(2)));
        V.Throws("TypeError", () => Named("Integer").Coerce(V.F(2)));
        V.Throws("TypeError", () => Named("Integer").Coerce(V.S("2")));
        V.Throws("TypeError", () => Named("Text").Coerce(V.I(2)));
        V.Eq(V.Null, ScriptType.NullableOf(Named("Integer")).Coerce(V.Null));
        V.Throws("TypeError", () => ScriptType.ListOf(Named("Integer")).Coerce(V.L(V.S("a"))));
    }

    [Fact]
    public void SlotsAreCoercedWithoutBoxingWhereThatIsPossible()
    {
        Assert.True(Named("Integer").TryCoerce(Slot.FromInteger(3), out Slot integer) && integer.IsInteger);
        Assert.True(Named("Number").TryCoerce(Slot.FromInteger(3), out Slot widened) && widened.IsNumber && widened.Number == 3);
        Assert.True(Named("Number").TryCoerce(Slot.FromNumber(0.5), out Slot number) && number.IsNumber);
        Assert.True(Named("Condition").TryCoerce(Slot.FromCondition(true), out Slot condition) && condition.IsCondition);
        Assert.True(Named("Any").TryCoerce(Slot.Null, out _));
        Assert.True(ScriptType.NullableOf(Named("Number")).TryCoerce(Slot.FromInteger(2), out Slot nullable) && nullable.IsNumber);
        Assert.False(Named("Integer").TryCoerce(Slot.FromNumber(2), out _));
        Assert.False(Named("Text").TryCoerce(Slot.FromInteger(2), out _));
        Assert.False(ScriptType.NullableOf(Named("Integer")).TryCoerce(Slot.Null, out _));
    }

    [Fact]
    public void CoercingASlotFallsBackToTheValueRules()
    {
        Assert.True(ScriptType.NullableOf(Named("Integer")).Coerce(Slot.Null).IsNull);
        Assert.Equal("a", ((TextValue)Named("Text").Coerce(Slot.FromReference(new TextValue("a"))).Value!).Text);
        V.Throws("TypeError", () => Named("Integer").Coerce(Slot.FromNumber(2)));
        V.Throws("TypeError", () => Named("Text").Coerce(Slot.FromInteger(2)));
    }

    [Fact]
    public void ExternalConversionParsesTextAndNumbers()
    {
        V.Eq(V.I(3), Named("Integer").FromExternal(V.S("3")));
        V.Eq(V.I(3), Named("Integer").FromExternal(V.F(3.0)));
        V.Throws("TypeError", () => Named("Integer").FromExternal(V.F(3.5)));
        V.Eq(V.F(2.5), Named("Number").FromExternal(V.S("2.5")));
        V.Throws("TypeError", () => Named("Number").FromExternal(V.S("NaN")));
        V.Eq(V.I(5), Named("Number").FromExternal(V.S("5")));
        V.Eq(V.F(5.5), Named("Number").FromExternal(V.S("5.5")));
        V.Eq(V.B(false), Named("Condition").FromExternal(V.S("False")));
        V.Throws("TypeError", () => Named("Condition").FromExternal(V.S("yes")));
        V.Eq(V.Ms(1500), Named("Duration").FromExternal(V.I(1500)));
        V.Eq(V.Ms(1500), Named("Duration").FromExternal(V.S("1.5Seconds")));
        V.Eq(new ColorValue(1, 2, 3, 4), Named("Color").FromExternal(V.S("#01020304")));
        V.Throws("TypeError", () => Named("Color").FromExternal(V.S("red")));
    }

    [Fact]
    public void ExternalConversionRecursesIntoContainersAndUnions()
    {
        V.Eq(V.Ints(1, 2), ScriptType.ListOf(Named("Integer")).FromExternal(V.Strings("1", "2")));
        V.Eq(V.M(("a", V.I(1))), ScriptType.MapOf(Named("Integer")).FromExternal(V.M(("a", V.S("1")))));
        ScriptType union = ScriptType.UnionOf([Named("Condition"), Named("Integer")]);
        V.Eq(V.I(4), union.FromExternal(V.S("4")));
        V.Eq(V.B(true), union.FromExternal(V.B(true)));
        V.Throws("TypeError", () => union.FromExternal(V.S("x")));
    }

    [Fact]
    public void MismatchMessagesNameTheTypes()
    {
        ScriptException exception = V.Throws("TypeError", () => Named("Integer").Coerce(V.S("a")));
        Assert.Contains("Integer", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Text", exception.Message, StringComparison.Ordinal);
    }

    private sealed class TestHandle(string name) : HandleValue
    {
        public override string TypeName { get; } = name;
    }
}
