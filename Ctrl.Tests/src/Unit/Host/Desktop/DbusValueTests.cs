namespace Markwardt.ControlScript.Tests;

public sealed class DbusValueTests
{
    [Theory]
    [InlineData("y")]
    [InlineData("b")]
    [InlineData("n")]
    [InlineData("q")]
    [InlineData("i")]
    [InlineData("u")]
    [InlineData("x")]
    [InlineData("t")]
    [InlineData("d")]
    [InlineData("s")]
    [InlineData("o")]
    [InlineData("g")]
    public void BasicValuesAreNotContainers(string signature)
        => Assert.False(new DbusValue { Signature = signature }.IsContainer);

    [Fact]
    public void ConstructorsSetTheSignature()
    {
        Assert.Equal("y", DbusValue.Byte(1).Signature);
        Assert.Equal("b", DbusValue.Boolean(true).Signature);
        Assert.Equal("n", DbusValue.Int16(1).Signature);
        Assert.Equal("q", DbusValue.UInt16(1).Signature);
        Assert.Equal("i", DbusValue.Int32(1).Signature);
        Assert.Equal("u", DbusValue.UInt32(1).Signature);
        Assert.Equal("x", DbusValue.Int64(1).Signature);
        Assert.Equal("t", DbusValue.UInt64(1).Signature);
        Assert.Equal("d", DbusValue.Double(1).Signature);
        Assert.Equal("s", DbusValue.String("a").Signature);
        Assert.Equal("o", DbusValue.ObjectPath("/").Signature);
        Assert.Equal("g", DbusValue.TypeSignature("s").Signature);
    }

    [Fact]
    public void ContainersBuildTheirSignatures()
    {
        Assert.Equal("v", DbusValue.Variant(DbusValue.Int32(1)).Signature);
        Assert.Equal("as", DbusValue.Array("s", []).Signature);
        Assert.Equal("(is)", DbusValue.Struct([DbusValue.Int32(1), DbusValue.String("a")]).Signature);
        Assert.Equal("{sv}", DbusValue.Entry(DbusValue.String("k"), DbusValue.Variant(DbusValue.Int32(1))).Signature);
        Assert.Equal("a{sv}", DbusValue.Dictionary([]).Signature);
        Assert.True(DbusValue.Variant(DbusValue.Int32(1)).IsContainer);
        Assert.True(DbusValue.Array("i", []).IsContainer);
        Assert.True(DbusValue.Struct([]).IsContainer);
    }

    [Fact]
    public void DictionaryWrapsEachValueInAVariant()
    {
        DbusValue dictionary = DbusValue.Dictionary([new("urgency", DbusValue.Byte(2))]);
        DbusValue entry = dictionary.Items[0];
        Assert.Equal("urgency", entry.Items[0].Scalar);
        Assert.Equal("v", entry.Items[1].Signature);
        Assert.Equal((byte)2, entry.Items[1].Items[0].Scalar);
    }
}
