namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class RegularExpressionLibraryTests
{
    private readonly CoreFixture fixture = new();

    [Fact]
    public async Task TestMatchesAnywhere()
    {
        V.Eq(V.B(true), await fixture.Call("RegularExpression", "Test", V.S(@"\d{3}"), V.S("abc 123 def")));
        V.Eq(V.B(false), await fixture.Call("RegularExpression", "Test", V.S(@"^\d{3}$"), V.S("abc 123 def")));
    }

    [Fact]
    public async Task FindReturnsAMatchRecordWithGroups()
    {
        RecordValue match = (RecordValue)await fixture.Call("RegularExpression", "Find", V.S(@"(?<year>\d{4})-(\d{2})"), V.S("on 2026-11 ok"));
        Assert.Equal("RegularExpressionMatch", match.TypeName);
        V.Eq(V.S("2026-11"), match.Get("Text"));
        V.Eq(V.I(3), match.Get("Index"));
        V.Eq(V.L(V.S("11"), V.S("2026")), match.Get("Groups"));
    }

    [Fact]
    public async Task FindExposesNamedGroupsAndUnmatchedGroups()
    {
        RecordValue match = (RecordValue)await fixture.Call("RegularExpression", "Find", V.S(@"(?<key>\w+)=(?<value>\d+)?"), V.S("a="));
        MapValue named = (MapValue)match.Get("NamedGroups");
        V.Eq(V.S("a"), named.Get("key"));
        V.Eq(V.Null, named.Get("value"));
        V.Eq(V.Null, ((ListValue)match.Get("Groups"))[1]);
    }

    [Fact]
    public async Task FindReturnsNullWithoutAMatchAndIndexCountsScalars()
    {
        V.Eq(V.Null, await fixture.Call("RegularExpression", "Find", V.S("x"), V.S("abc")));
        RecordValue match = (RecordValue)await fixture.Call("RegularExpression", "Find", V.S("b"), V.S("\U0001F600b"));
        V.Eq(V.I(1), match.Get("Index"));
    }

    [Fact]
    public async Task FindAllReturnsEveryMatch()
    {
        ListValue matches = (ListValue)await fixture.Call("RegularExpression", "FindAll", V.S(@"\d+"), V.S("a1 b22 c333"));
        Assert.Equal(["1", "22", "333"], matches.Items.Select(match => ((StringValue)((RecordValue)match).Get("Text")).Text));
        V.Eq(V.L(), await fixture.Call("RegularExpression", "FindAll", V.S(@"\d+"), V.S("none")));
    }

    [Fact]
    public async Task ReplaceUsesNumberedAndNamedGroups()
    {
        V.Eq(V.S("2026/11"), await fixture.Call("RegularExpression", "Replace", V.S(@"(\d+)-(\d+)"), V.S("2026-11"), V.S("$1/$2")));
        V.Eq(V.S("[a]"), await fixture.Call("RegularExpression", "Replace", V.S(@"(?<n>\w)"), V.S("a"), V.S("[${n}]")));
    }

    [Fact]
    public async Task SplitSplitsOnMatches()
        => V.Eq(V.Strings("a", "b", "c"), await fixture.Call("RegularExpression", "Split", V.S(@"\s*[,;]\s*"), V.S("a , b;c")));

    [Fact]
    public async Task InvalidPatternsThrowValueError()
        => await V.ThrowsTask("ValueError", async () => await fixture.Call("RegularExpression", "Test", V.S("("), V.S("x")));

    [Fact]
    public async Task CatastrophicPatternsTimeOut()
    {
        string subject = new string('a', 40) + "!";
        await V.ThrowsTask("TimeoutError", async () => await fixture.Call("RegularExpression", "Test", V.S("^(a+)+$"), V.S(subject)));
    }
}
