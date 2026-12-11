namespace Markwardt.ControlScript.Tests;

public sealed class ValueListTests
{
    [Fact]
    public void ItemsReadBackAsTheValuesThatWereAdded()
    {
        ValueList list = [new IntegerValue(3), new NumberValue(2.5), ConditionValue.True, new TextValue("x"), NullValue.Instance];

        Assert.Equal(5, list.Count);
        Assert.Equal(new IntegerValue(3), list[0]);
        Assert.Equal(new NumberValue(2.5), list[1]);
        Assert.Same(ConditionValue.True, list[2]);
        Assert.Equal(new TextValue("x"), list[3]);
        Assert.Same(NullValue.Instance, list[4]);
    }

    [Fact]
    public void SlotsAreReadAndWrittenWithoutBoxing()
    {
        ValueList list = [];
        list.AddSlot(Slot.FromInteger(5_000_000_000));
        list.AddSlot(Slot.FromNumber(0.25));
        list.SetSlot(0, Slot.FromInteger(-1));

        Assert.True(list.GetSlot(0).IsInteger);
        Assert.Equal(-1, list.GetSlot(0).Integer);
        Assert.True(list.GetSlot(1).IsNumber);
        Assert.Equal(0.25, list.GetSlot(1).Number);
    }

    [Fact]
    public void InsertAndRemoveShiftTheItems()
    {
        ValueList list = [new IntegerValue(1), new IntegerValue(3)];
        list.Insert(1, new IntegerValue(2));
        list.Insert(3, new IntegerValue(4));
        list.Insert(0, new IntegerValue(0));

        Assert.Equal([0L, 1L, 2L, 3L, 4L], list.Select(item => ((IntegerValue)item).Value));

        list.RemoveAt(0);
        list.RemoveAt(list.Count - 1);

        Assert.Equal([1L, 2L, 3L], list.Select(item => ((IntegerValue)item).Value));
        Assert.True(list.Remove(new IntegerValue(2)));
        Assert.False(list.Remove(new IntegerValue(9)));
        Assert.Equal(2, list.Count);
    }

    [Fact]
    public void SearchingUsesTheLanguageEquality()
    {
        ValueList list = [new IntegerValue(1), new NumberValue(2.0), new TextValue("a"), ListValue.Of([new IntegerValue(1)])];

        Assert.Equal(1, list.IndexOf(new IntegerValue(2)));
        Assert.Equal(0, list.IndexOf(new NumberValue(1.0)));
        Assert.Contains(new TextValue("a"), list);
        Assert.Contains(ListValue.Of([new IntegerValue(1)]), list);
        Assert.DoesNotContain(ConditionValue.True, list);
        Assert.Equal(2, list.FindIndex(item => item is TextValue));
        Assert.Equal(-1, list.FindIndex(item => item is ColorValue));
    }

    [Fact]
    public void ClearAndReverseWork()
    {
        ValueList list = [new IntegerValue(1), new IntegerValue(2), new IntegerValue(3)];
        list.Reverse();

        Assert.Equal([3L, 2L, 1L], list.Select(item => ((IntegerValue)item).Value));

        list.Clear();

        Assert.Empty(list);
        list.Add(new IntegerValue(7));
        Assert.Equal(new IntegerValue(7), Assert.Single(list));
    }

    [Fact]
    public void GrowthKeepsEveryItem()
    {
        ValueList list = [];
        for (int index = 0; index < 1000; index++)
        {
            list.AddSlot(Slot.FromInteger(index * 3));
        }

        Assert.Equal(1000, list.Count);
        Assert.Equal(2997, list.GetSlot(999).Integer);
    }

    [Fact]
    public void AddRangeCopiesFromAnotherListAndAnySequence()
    {
        ValueList source = [new IntegerValue(1), new NumberValue(2)];
        ValueList target = [new TextValue("x")];
        target.AddRange(source);
        target.AddRange(new ScriptValue[] { ConditionValue.False });

        Assert.Equal(4, target.Count);
        Assert.True(target.GetSlot(2).IsNumber);
        Assert.True(target.GetSlot(3).IsCondition);
    }

    [Fact]
    public void EnumerationSeesItemsAddedWhileItRuns()
    {
        ValueList list = [new IntegerValue(1)];
        int seen = 0;
        foreach (ScriptValue item in list)
        {
            seen++;
            if (seen < 4)
            {
                list.Add(item);
            }
        }

        Assert.Equal(4, seen);
    }

    [Fact]
    public void CopyToWritesBoxedItems()
    {
        ValueList list = [new IntegerValue(1), new NumberValue(2)];
        ScriptValue[] target = new ScriptValue[3];
        list.CopyTo(target, 1);

        Assert.Null(target[0]);
        Assert.Equal(new IntegerValue(1), target[1]);
        Assert.Equal(new NumberValue(2), target[2]);
    }

    [Fact]
    public void APositionOutsideTheListThrows()
    {
        ValueList list = [new IntegerValue(1)];

        Assert.Throws<ArgumentOutOfRangeException>(() => list.GetSlot(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => list.GetSlot(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => list.SetSlot(1, Slot.Null));
        Assert.Throws<ArgumentOutOfRangeException>(() => list.RemoveAt(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => list.Insert(2, Slot.Null.Value!));
    }

    [Fact]
    public void ListValueRaisesChangedForSlotWrites()
    {
        ListValue list = new();
        int changes = 0;
        list.Changed += _ => changes++;

        list.AddSlot(Slot.FromInteger(1));
        list.SetSlot(0, Slot.FromInteger(2));

        Assert.Equal(2, changes);
        Assert.Equal(2, list.GetSlot(0).Integer);
    }

    [Fact]
    public void ListsAreEqualByTheirItems()
    {
        ListValue first = ListValue.Of([new IntegerValue(1), new NumberValue(2.5), ConditionValue.True]);

        Assert.Equal(first, ListValue.Of([new NumberValue(1.0), new NumberValue(2.5), ConditionValue.True]));
        Assert.NotEqual(first, ListValue.Of([new IntegerValue(1), new NumberValue(2.5), ConditionValue.False]));
        Assert.NotEqual(first, ListValue.Of([new IntegerValue(1)]));
    }
}
