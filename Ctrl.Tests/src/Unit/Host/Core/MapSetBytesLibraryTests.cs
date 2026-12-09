namespace Markwardt.ControlScript.Tests;

public sealed class MapSetBytesLibraryTests
{
    private readonly CoreFixture fixture = new();

    [Fact]
    public async Task MapKeysValuesAndEntriesKeepInsertionOrder()
    {
        MapValue map = V.M(("b", V.I(2)), ("a", V.I(1)));
        V.Eq(V.Strings("b", "a"), await fixture.Method(map, "Keys"));
        V.Eq(V.Ints(2, 1), await fixture.Method(map, "Values"));
        V.Eq(V.L(V.L(V.S("b"), V.I(2)), V.L(V.S("a"), V.I(1))), await fixture.Method(map, "Entries"));
        V.Eq(V.I(2), fixture.Property(map, "Length"));
    }

    [Fact]
    public async Task MapLookupAndMutation()
    {
        MapValue map = V.M(("a", V.I(1)));
        V.Eq(V.B(true), await fixture.Method(map, "ContainsKey", V.S("a")));
        V.Eq(V.B(false), await fixture.Method(map, "ContainsKey", V.S("b")));
        V.Eq(V.I(1), await fixture.Method(map, "Get", V.S("a")));
        V.Eq(V.Null, await fixture.Method(map, "Get", V.S("b")));
        V.Eq(V.I(9), await fixture.Method(map, "Get", V.S("b"), V.I(9)));
        await fixture.Method(map, "Set", V.S("two words"), V.I(2));
        V.Eq(V.I(2), map.Get("two words"));
        V.Eq(V.I(2), await fixture.Method(map, "Remove", V.S("two words")));
        V.Eq(V.Null, await fixture.Method(map, "Remove", V.S("two words")));
        await fixture.Method(map, "Clear");
        Assert.Equal(0, map.Count);
    }

    [Fact]
    public async Task MapUpdateMutatesAndMergeReturnsANewMap()
    {
        MapValue map = V.M(("a", V.I(1)), ("b", V.I(2)));
        MapValue other = V.M(("b", V.I(20)), ("c", V.I(30)));
        MapValue merged = (MapValue)await fixture.Method(map, "Merge", other);
        V.Eq(V.M(("a", V.I(1)), ("b", V.I(20)), ("c", V.I(30))), merged);
        V.Eq(V.M(("a", V.I(1)), ("b", V.I(2))), map);
        await fixture.Method(map, "Update", other);
        V.Eq(merged, map);
        Assert.Equal(["a", "b", "c"], map.Entries.Keys);
    }

    [Fact]
    public async Task MapSelectValuesWhereAndKeyFilters()
    {
        MapValue map = V.M(("a", V.I(1)), ("b", V.I(2)), ("c", V.I(3)));
        V.Eq(V.M(("a", V.I(10)), ("b", V.I(20)), ("c", V.I(30))), await fixture.Method(map, "SelectValues", V.Fn(items => V.I(((IntegerValue)items[0]).Value * 10))));
        V.Eq(V.M(("a", V.S("a")), ("b", V.S("b")), ("c", V.S("c"))), await fixture.Method(map, "SelectValues", V.Fn(items => items[1])));
        V.Eq(V.M(("b", V.I(2)), ("c", V.I(3))), await fixture.Method(map, "Where", V.Fn(items => V.B(((IntegerValue)items[1]).Value > 1))));
        V.Eq(V.M(("a", V.I(1))), await fixture.Method(map, "Where", V.Fn(items => V.B(((StringValue)items[0]).Text == "a"))));
        V.Eq(V.M(("a", V.I(1)), ("c", V.I(3))), await fixture.Method(map, "PickKeys", V.Strings("a", "c", "zzz")));
        V.Eq(V.M(("b", V.I(2))), await fixture.Method(map, "OmitKeys", V.Strings("a", "c")));
        await V.ThrowsTask("TypeError", async () => await fixture.Method(map, "PickKeys", V.Ints(1)));
    }

    [Fact]
    public async Task MapCloneIsShallowUnlessDeep()
    {
        ListValue inner = V.Ints(1);
        MapValue map = V.M(("l", inner));
        MapValue shallow = (MapValue)await fixture.Method(map, "Clone");
        MapValue deep = (MapValue)await fixture.Method(map, "Clone", V.B(true));
        inner.Add(V.I(2));
        V.Eq(V.Ints(1, 2), shallow.Get("l"));
        V.Eq(V.Ints(1), deep.Get("l"));
    }

    [Fact]
    public async Task SetMembersReportWhetherTheSetChanged()
    {
        SetValue set = new();
        V.Eq(V.B(true), await fixture.Method(set, "Add", V.I(1), V.I(2)));
        V.Eq(V.B(false), await fixture.Method(set, "Add", V.I(1), V.F(2)));
        V.Eq(V.I(2), fixture.Property(set, "Length"));
        V.Eq(V.B(true), await fixture.Method(set, "Contains", V.F(1)));
        V.Eq(V.B(true), await fixture.Method(set, "Remove", V.I(1)));
        V.Eq(V.B(false), await fixture.Method(set, "Remove", V.I(1)));
        await fixture.Method(set, "Clear");
        Assert.Equal(0, set.Count);
    }

    [Fact]
    public async Task SetAlgebraReturnsNewSetsInInsertionOrder()
    {
        SetValue first = SetValue.Of([V.I(1), V.I(2), V.I(3)]);
        SetValue second = SetValue.Of([V.I(3), V.I(4)]);
        V.Eq(V.Ints(1, 2, 3, 4), await fixture.Method(await fixture.Method(first, "Union", second), "ToList"));
        V.Eq(V.Ints(3), await fixture.Method(await fixture.Method(first, "Intersect", second), "ToList"));
        V.Eq(V.Ints(1, 2), await fixture.Method(await fixture.Method(first, "Subtract", second), "ToList"));
        V.Eq(V.Ints(1, 2, 3, 4), await fixture.Method(await fixture.Method(first, "Union", V.Ints(4)), "ToList"));
        V.Eq(V.Ints(1, 2, 3), await fixture.Method(first, "ToList"));
        Assert.Equal(3, first.Count);
    }

    [Fact]
    public async Task BytesLengthIndexingSliceAndConversions()
    {
        BytesValue bytes = new("héllo"u8);
        V.Eq(V.I(6), fixture.Property(bytes, "Length"));
        V.Eq(V.S("héllo"), await fixture.Method(bytes, "ToText"));
        V.Eq(V.S("aMOpbGxv"), await fixture.Method(bytes, "ToBase64"));
        V.Eq(new BytesValue("h"u8), await fixture.Method(bytes, "Slice", V.I(0), V.I(1)));
        V.Eq(new BytesValue("llo"u8), await fixture.Method(bytes, "Slice", V.I(3)));
        await V.ThrowsTask("ValueError", async () => await fixture.Method(new BytesValue(new byte[] { 0xFF, 0xFE }), "ToText"));
    }
}
