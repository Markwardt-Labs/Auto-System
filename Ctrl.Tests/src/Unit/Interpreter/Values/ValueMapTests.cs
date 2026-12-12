namespace Markwardt.ControlScript.Tests;

public sealed class ValueMapTests
{
    [Fact]
    public void ValuesReadBackAsTheValuesThatWereSet()
    {
        ValueMap map = new();
        map["i"] = new IntegerValue(3);
        map["n"] = new NumberValue(2.5);
        map["c"] = ConditionValue.True;
        map["t"] = new TextValue("x");

        Assert.Equal(new IntegerValue(3), map["i"]);
        Assert.Equal(new NumberValue(2.5), map["n"]);
        Assert.Same(ConditionValue.True, map["c"]);
        Assert.Equal(new TextValue("x"), map["t"]);
        Assert.Equal(["i", "n", "c", "t"], map.Keys);
    }

    [Fact]
    public void SlotsAreReadAndWrittenWithoutBoxingAndKeepTheirPosition()
    {
        ValueMap map = new();
        map.SetSlot("a", Slot.FromInteger(1));
        map.SetSlot("b", Slot.FromNumber(0.5));
        map.SetSlot("a", Slot.FromInteger(7));

        Assert.True(map.TryGetSlot("a", out Slot first));
        Assert.True(first.IsInteger);
        Assert.Equal(7, first.Integer);
        Assert.True(map.TryGetSlot("b", out Slot second));
        Assert.True(second.IsNumber);
        Assert.False(map.TryGetSlot("missing", out _));
        Assert.Equal(["a", "b"], map.Keys);
    }

    [Fact]
    public void RemovingGivesTheOldValueAndEnumerationFollowsInsertionOrder()
    {
        ValueMap map = new();
        map.Add("x", new IntegerValue(1));
        map.Add("y", new IntegerValue(2));
        map.Add("z", new IntegerValue(3));

        Assert.True(map.Remove("y", out ScriptValue? old));
        Assert.Equal(new IntegerValue(2), old);
        Assert.False(map.Remove("y", out ScriptValue? none));
        Assert.Null(none);
        Assert.False(map.TryAdd("x", new IntegerValue(9)));
        Assert.Equal(["x", "z"], map.Select(entry => entry.Key));
        Assert.Equal([new IntegerValue(1), new IntegerValue(3)], map.Values);
        Assert.Equal(2, map.Count);

        map.Clear();

        Assert.Empty(map);
    }

    [Fact]
    public void AMapValueReadsAMissingKeyAsNullAndNotifiesOnSlotWrites()
    {
        MapValue map = new();
        int changes = 0;
        map.Changed += _ => changes++;

        map.SetSlot("count", Slot.FromInteger(4));

        Assert.True(map.GetSlot("count").IsInteger);
        Assert.True(map.GetSlot("missing").IsNull);
        Assert.Equal(new IntegerValue(4), map.Get("count"));
        Assert.Equal(1, changes);
    }
}
