namespace Markwardt.ControlScript.Tests;

public sealed class SlotTests
{
    [Fact]
    public void AnIntegerIsHeldAsBits()
    {
        Slot slot = Slot.FromInteger(-5000000000);

        Assert.True(slot.IsInteger);
        Assert.True(slot.IsPrimitive);
        Assert.False(slot.IsNumber || slot.IsCondition || slot.IsEmpty || slot.IsNull);
        Assert.Equal(-5000000000, slot.Integer);
        Assert.Null(slot.Reference);
    }

    [Fact]
    public void ANumberKeepsItsBitsIncludingNotANumber()
    {
        Assert.Equal(2.5, Slot.FromNumber(2.5).Number);
        Assert.Equal(-0.0, Slot.FromNumber(-0.0).Number);
        Assert.True(double.IsNaN(Slot.FromNumber(double.NaN).Number));
        Assert.True(Slot.FromNumber(1).IsNumber);
        Assert.False(Slot.FromNumber(1).IsInteger);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AConditionIsHeldAsBits(bool value)
    {
        Slot slot = Slot.FromCondition(value);

        Assert.True(slot.IsCondition);
        Assert.Equal(value, slot.Condition);
        Assert.Same(ConditionValue.Of(value), slot.Value);
    }

    [Fact]
    public void AnEmptySlotHoldsNothing()
    {
        Assert.True(Slot.Empty.IsEmpty);
        Assert.Null(Slot.Empty.Value);
        Assert.False(Slot.Empty.IsNull);
        Assert.True(Slot.From(null).IsEmpty);
    }

    [Fact]
    public void NullIsHeldByReferenceAndIsNotEmpty()
    {
        Assert.True(Slot.Null.IsNull);
        Assert.False(Slot.Null.IsEmpty);
        Assert.False(Slot.Null.IsPrimitive);
        Assert.Same(NullValue.Instance, Slot.Null.Value);
        Assert.True(Slot.From(NullValue.Instance).IsNull);
    }

    [Fact]
    public void FromUnboxesTheThreeValueTypes()
    {
        Assert.True(Slot.From(new IntegerValue(7)).IsInteger);
        Assert.True(Slot.From(new NumberValue(7)).IsNumber);
        Assert.True(Slot.From(ConditionValue.True).IsCondition);
        Assert.False(Slot.From(new TextValue("7")).IsPrimitive);
    }

    [Fact]
    public void OtherValuesAreHeldByReference()
    {
        TextValue text = new("hello");
        ListValue list = new();

        Assert.Same(text, Slot.From(text).Reference);
        Assert.Same(list, Slot.FromReference(list).Value);
        Assert.Same(list, Slot.FromReference(list).Reference);
    }

    [Fact]
    public void BoxingGivesAnEqualValue()
    {
        Assert.Equal(new IntegerValue(1_000_000), Slot.FromInteger(1_000_000).Value);
        Assert.Equal(new NumberValue(0.1), Slot.FromNumber(0.1).Value);
        Assert.Equal(ConditionValue.False, Slot.FromCondition(false).Value);
        Assert.Same(IntegerValue.Of(3), Slot.FromInteger(3).Value);
    }

    [Fact]
    public void ASlotIsTheSizeOfTwoWords()
        => Assert.Equal(2 * IntPtr.Size, System.Runtime.CompilerServices.Unsafe.SizeOf<Slot>());
}
