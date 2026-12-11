namespace Markwardt.ControlScript.Tests;

public sealed class StringLibraryTests
{
    private readonly CoreFixture fixture = new();

    [Fact]
    public void LengthCountsUnicodeScalarValues()
    {
        V.Eq(V.I(3), fixture.Property(V.S("a\U0001F600b"), "Length"));
        V.Eq(V.I(0), fixture.Property(V.S(string.Empty), "Length"));
    }

    [Fact]
    public async Task CaseConversionUsesTheInvariantCulture()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            V.Eq(V.S("TITLE"), await fixture.Method(V.S("title"), "ToUpperCase"));
            V.Eq(V.S("title"), await fixture.Method(V.S("TITLE"), "ToLowerCase"));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public async Task TrimMethodsRemoveWhitespace()
    {
        V.Eq(V.S("a b"), await fixture.Method(V.S("  a b\t\n"), "Trim"));
        V.Eq(V.S("a b  "), await fixture.Method(V.S("  a b  "), "TrimStart"));
        V.Eq(V.S("  a b"), await fixture.Method(V.S("  a b  "), "TrimEnd"));
    }

    [Fact]
    public async Task SplitWithASeparatorKeepsEmptyParts()
    {
        V.Eq(V.Strings("a", "b", string.Empty, "c"), await fixture.Method(V.S("a,b,,c"), "Split", V.S(",")));
        V.Eq(V.Strings("a", "b,c"), await fixture.Method(V.S("a,b,c"), "Split", V.S(","), V.I(2)));
        V.Eq(V.Strings("a--b"), await fixture.Method(V.S("a--b"), "Split", V.S(",")));
        V.Eq(V.Strings("a", "b"), await fixture.Method(V.S("a--b"), "Split", V.S("--")));
        await V.ThrowsTask("ValueError", async () => await fixture.Method(V.S("a"), "Split", V.S(string.Empty)));
        await V.ThrowsTask("ValueError", async () => await fixture.Method(V.S("a"), "Split", V.S(","), V.I(-1)));
    }

    [Fact]
    public async Task SplitWithoutASeparatorSplitsOnWhitespaceRuns()
    {
        V.Eq(V.Strings("a", "b", "c"), await fixture.Method(V.S("  a  b \t c\n"), "Split"));
        V.Eq(V.Strings(), await fixture.Method(V.S(string.Empty), "Split"));
        V.Eq(V.Strings(), await fixture.Method(V.S("   "), "Split"));
        V.Eq(V.Strings("a", "b  c"), await fixture.Method(V.S("a b  c"), "Split", V.Null, V.I(2)));
    }

    [Fact]
    public async Task SplitArgumentsHonorsQuotesAndBackslashes()
    {
        V.Eq(V.Strings("a", "b c", "d e", "f g"), await fixture.Method(V.S("a \"b c\" 'd e' f\\ g"), "SplitArguments"));
        V.Eq(V.Strings("a\"b", "c"), await fixture.Method(V.S("\"a\\\"b\" c"), "SplitArguments"));
        V.Eq(V.Strings("x", string.Empty), await fixture.Method(V.S("x \"\""), "SplitArguments"));
        V.Eq(V.Strings("ab"), await fixture.Method(V.S("a\"\"b"), "SplitArguments"));
        V.Eq(V.Strings("a\\nb"), await fixture.Method(V.S("\"a\\nb\""), "SplitArguments"));
        V.Eq(V.Strings(), await fixture.Method(V.S("  "), "SplitArguments"));
        await V.ThrowsTask("ValueError", async () => await fixture.Method(V.S("\"open"), "SplitArguments"));
        await V.ThrowsTask("ValueError", async () => await fixture.Method(V.S("'open"), "SplitArguments"));
    }

    [Fact]
    public async Task LinesSplitsOnLineEndingsDroppingOneTrailingEmptyLine()
    {
        V.Eq(V.Strings("a", "b", "c"), await fixture.Method(V.S("a\nb\r\nc\n"), "Lines"));
        V.Eq(V.Strings("a", string.Empty), await fixture.Method(V.S("a\n\n"), "Lines"));
        V.Eq(V.Strings(), await fixture.Method(V.S(string.Empty), "Lines"));
        V.Eq(V.Strings("a"), await fixture.Method(V.S("a"), "Lines"));
    }

    [Fact]
    public async Task CharactersReturnsOneScalarStrings()
        => V.Eq(V.Strings("a", "\U0001F600", "b"), await fixture.Method(V.S("a\U0001F600b"), "Characters"));

    [Fact]
    public async Task StartsWithEndsWithAndContainsAreOrdinal()
    {
        V.Eq(V.B(true), await fixture.Method(V.S("Hello"), "StartsWith", V.S("He")));
        V.Eq(V.B(false), await fixture.Method(V.S("Hello"), "StartsWith", V.S("he")));
        V.Eq(V.B(true), await fixture.Method(V.S("Hello"), "EndsWith", V.S("llo")));
        V.Eq(V.B(true), await fixture.Method(V.S("Hello"), "Contains", V.S("ell")));
        V.Eq(V.B(true), await fixture.Method(V.S("Hello"), "Contains", V.S(string.Empty)));
        await V.ThrowsTask("TypeError", async () => await fixture.Method(V.S("Hello"), "Contains", V.I(1)));
    }

    [Fact]
    public async Task IndexOfReturnsScalarIndexes()
    {
        V.Eq(V.I(2), await fixture.Method(V.S("a\U0001F600bc"), "IndexOf", V.S("b")));
        V.Eq(V.I(3), await fixture.Method(V.S("a\U0001F600bc"), "IndexOf", V.S("c")));
        V.Eq(V.I(-1), await fixture.Method(V.S("abc"), "IndexOf", V.S("z")));
        V.Eq(V.I(3), await fixture.Method(V.S("abab"), "IndexOf", V.S("b"), V.I(2)));
        V.Eq(V.I(-1), await fixture.Method(V.S("abab"), "IndexOf", V.S("b"), V.I(10)));
        V.Eq(V.I(1), await fixture.Method(V.S("abab"), "IndexOf", V.S("b"), V.I(-5)));
    }

    [Fact]
    public async Task ReplaceReplacesAllOrTheFirstCount()
    {
        V.Eq(V.S("b-b-b"), await fixture.Method(V.S("a-a-a"), "Replace", V.S("a"), V.S("b")));
        V.Eq(V.S("b-b-a"), await fixture.Method(V.S("a-a-a"), "Replace", V.S("a"), V.S("b"), V.I(2)));
        V.Eq(V.S("a-a-a"), await fixture.Method(V.S("a-a-a"), "Replace", V.S("a"), V.S("b"), V.I(0)));
        V.Eq(V.S("aa"), await fixture.Method(V.S("a.a"), "Replace", V.S("."), V.S(string.Empty)));
        await V.ThrowsTask("ValueError", async () => await fixture.Method(V.S("a"), "Replace", V.S(string.Empty), V.S("x")));
    }

    [Fact]
    public async Task RepeatRepeatsTheString()
    {
        V.Eq(V.S("ababab"), await fixture.Method(V.S("ab"), "Repeat", V.I(3)));
        V.Eq(V.S(string.Empty), await fixture.Method(V.S("ab"), "Repeat", V.I(0)));
        await V.ThrowsTask("ValueError", async () => await fixture.Method(V.S("ab"), "Repeat", V.I(-1)));
        await V.ThrowsTask("ValueError", async () => await fixture.Method(V.S("abcdefghij"), "Repeat", V.I(1_000_000_000)));
    }

    [Fact]
    public async Task PaddingCountsScalarsAndRequiresOneCharacter()
    {
        V.Eq(V.S("005"), await fixture.Method(V.S("5"), "PadStart", V.I(3), V.S("0")));
        V.Eq(V.S("5  "), await fixture.Method(V.S("5"), "PadEnd", V.I(3)));
        V.Eq(V.S("x\U0001F600\U0001F600"), await fixture.Method(V.S("x"), "PadEnd", V.I(3), V.S("\U0001F600")));
        V.Eq(V.S("abc"), await fixture.Method(V.S("abc"), "PadStart", V.I(2)));
        await V.ThrowsTask("ValueError", async () => await fixture.Method(V.S("a"), "PadStart", V.I(3), V.S("ab")));
    }

    [Fact]
    public async Task ToIntegerAndToFloatTakeAFallback()
    {
        V.Eq(V.I(5), await fixture.Method(V.S("5"), "ToInteger"));
        V.Eq(V.I(-1), await fixture.Method(V.S("x"), "ToInteger", V.I(-1)));
        V.Eq(V.F(1.5), await fixture.Method(V.S("1.5"), "ToNumber"));
        V.Eq(V.Null, await fixture.Method(V.S("x"), "ToNumber", V.Null));
        await V.ThrowsTask("ValueError", async () => await fixture.Method(V.S("x"), "ToInteger"));
    }

    [Fact]
    public async Task ToBytesEncodesUtf8()
        => V.Eq(new BytesValue(new byte[] { 0xC3, 0xA9 }), await fixture.Method(V.S("\u00E9"), "ToBytes"));

    [Fact]
    public async Task MethodsCheckTheirArgumentNames()
    {
        ScriptException exception = await V.ThrowsTask("TypeError", async () => await fixture.Method(V.S("a"), "Split", new CallArguments { Named = [new("seperator", V.S(","))] }));
        Assert.Contains("separator", exception.Message, StringComparison.Ordinal);
        V.Eq(V.Strings("a", "b"), await fixture.Method(V.S("a,b"), "Split", new CallArguments { Named = [new("separator", V.S(","))] }));
    }
}
