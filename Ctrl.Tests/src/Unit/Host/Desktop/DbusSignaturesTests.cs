namespace Markwardt.ControlScript.Tests;

public sealed class DbusSignaturesTests
{
    [Theory]
    [InlineData("s", 0, 1)]
    [InlineData("ii", 0, 1)]
    [InlineData("ii", 1, 1)]
    [InlineData("as", 0, 2)]
    [InlineData("aas", 0, 3)]
    [InlineData("a{sv}", 0, 5)]
    [InlineData("a{sas}", 0, 6)]
    [InlineData("(ii)", 0, 4)]
    [InlineData("(i(ss))", 0, 7)]
    [InlineData("a(ii)s", 0, 5)]
    [InlineData("a(ii)s", 5, 1)]
    [InlineData("v", 0, 1)]
    [InlineData("susssasa{sv}i", 5, 2)]
    [InlineData("susssasa{sv}i", 7, 5)]
    public void TypeLengthMeasuresOneCompleteType(string signature, int start, int length)
        => Assert.Equal(length, signature.TypeLength(start));

    [Theory]
    [InlineData("z")]
    [InlineData("a")]
    [InlineData("(ii")]
    [InlineData("a{sv")]
    [InlineData("s?")]
    public void MalformedSignaturesThrow(string signature)
        => Assert.Throws<FormatException>(() => signature.SplitTypes());

    [Theory]
    [InlineData("", 0)]
    [InlineData("s", 1)]
    [InlineData("susssasa{sv}i", 8)]
    [InlineData("a{sv}(ii)v", 3)]
    [InlineData("aaaay", 1)]
    public void SplitTypesCountsTheCompleteTypes(string signature, int count)
        => Assert.Equal(count, signature.SplitTypes().Count);

    [Fact]
    public void SplitTypesKeepsEachTypeWhole()
        => Assert.Equal(["s", "u", "s", "s", "s", "as", "a{sv}", "i"], "susssasa{sv}i".SplitTypes());

    [Theory]
    [InlineData("(ii)", "i,i")]
    [InlineData("{sv}", "s,v")]
    [InlineData("(s(ii)as)", "s,(ii),as")]
    [InlineData("{sa{sv}}", "s,a{sv}")]
    public void MemberTypesListsTheInnerTypes(string signature, string expected)
        => Assert.Equal(expected, string.Join(',', signature.MemberTypes()));

    [Theory]
    [InlineData("/", true)]
    [InlineData("/org", true)]
    [InlineData("/org/freedesktop/DBus", true)]
    [InlineData("/a_b/C1", true)]
    [InlineData("", false)]
    [InlineData("org", false)]
    [InlineData("/org/", false)]
    [InlineData("//org", false)]
    [InlineData("/org//x", false)]
    [InlineData("/org/x-y", false)]
    [InlineData("/org/x y", false)]
    [InlineData("/org/é", false)]
    public void ObjectPathsAreValidated(string path, bool valid)
        => Assert.Equal(valid, path.IsObjectPath());
}
