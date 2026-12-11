namespace Markwardt.ControlScript.Tests;

public sealed class SlotCursorTests
{
    [Fact]
    public void AListCursorReadsTheItemsInOrder()
    {
        ListCursor cursor = new(ListValue.Of([new IntegerValue(4), new NumberValue(1.5), ConditionValue.True]));

        Assert.True(cursor.MoveNext());
        Assert.Equal(4, cursor.Current.Integer);
        Assert.True(cursor.MoveNext());
        Assert.Equal(1.5, cursor.Current.Number);
        Assert.True(cursor.MoveNext());
        Assert.True(cursor.Current.Condition);
        Assert.False(cursor.MoveNext());
    }

    [Fact]
    public void AListCursorSeesAnItemAddedWhileItRuns()
    {
        ListValue list = ListValue.Of([new IntegerValue(1)]);
        ListCursor cursor = new(list);
        int steps = 0;
        while (cursor.MoveNext())
        {
            steps++;
            if (steps < 3)
            {
                list.AddSlot(Slot.FromInteger(steps));
            }
        }

        Assert.Equal(3, steps);
    }

    [Fact]
    public void AListCursorStopsWhenTheListShrinks()
    {
        ListValue list = ListValue.Of([new IntegerValue(1), new IntegerValue(2), new IntegerValue(3)]);
        ListCursor cursor = new(list);

        Assert.True(cursor.MoveNext());
        list.Clear();

        Assert.False(cursor.MoveNext());
    }

    [Fact]
    public void AnEmptyListHasNoItems()
        => Assert.False(new ListCursor(new ListValue()).MoveNext());
}
