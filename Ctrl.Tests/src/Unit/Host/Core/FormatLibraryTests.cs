namespace Markwardt.ControlScript.Tests;

public sealed class FormatLibraryTests : IDisposable
{
    public FormatLibraryTests()
    {
        CultureInfo.CurrentCulture = new CultureInfo("en-US");
    }

    private readonly CultureInfo original = CultureInfo.CurrentCulture;
    private readonly CoreFixture fixture = new();

    public void Dispose()
        => CultureInfo.CurrentCulture = original;

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1610612736, "1.5 GB")]
    [InlineData(1125899906842624, "1.0 PB")]
    public async Task BytesUseBinaryUnits(long count, string expected)
        => V.Eq(V.S(expected), await fixture.Call("Format", "Bytes", V.I(count)));

    [Fact]
    public async Task BytesHonorDecimalsAndNegatives()
    {
        V.Eq(V.S("1.50 KB"), await fixture.Call("Format", "Bytes", V.I(1536), V.I(2)));
        V.Eq(V.S("2 KB"), await fixture.Call("Format", "Bytes", V.I(2048), V.I(0)));
        V.Eq(V.S("-1.5 KB"), await fixture.Call("Format", "Bytes", V.I(-1536)));
        await V.ThrowsTask("ValueError", async () => await fixture.Call("Format", "Bytes", V.I(1), V.I(-1)));
    }

    [Theory]
    [InlineData(125, "2m 5s")]
    [InlineData(300, "5m")]
    [InlineData(45, "45s")]
    [InlineData(3720, "1h 2m")]
    [InlineData(3605, "1h 5s")]
    [InlineData(90061, "1d 1h")]
    [InlineData(0, "0s")]
    [InlineData(-125, "-2m 5s")]
    public async Task DurationShowsTheTwoLargestNonZeroUnits(double seconds, string expected)
        => V.Eq(V.S(expected), await fixture.Call("Format", "Duration", V.Sec(seconds)));

    [Fact]
    public async Task DurationBelowOneSecondShowsMilliseconds()
    {
        V.Eq(V.S("250ms"), await fixture.Call("Format", "Duration", V.Ms(250)));
        V.Eq(V.S("0s"), await fixture.Call("Format", "Duration", V.Ms(0.1)));
    }

    [Theory]
    [InlineData(1500, "25:00")]
    [InlineData(3723, "1:02:03")]
    [InlineData(5, "0:05")]
    [InlineData(59.9, "0:59")]
    [InlineData(0, "0:00")]
    [InlineData(-65, "-1:05")]
    [InlineData(90000, "25:00:00")]
    public async Task ClockShowsACountdownFace(double seconds, string expected)
        => V.Eq(V.S(expected), await fixture.Call("Format", "Clock", V.Sec(seconds)));

    [Fact]
    public async Task NumberGroupsDigitsByTheCurrentCulture()
    {
        V.Eq(V.S("1,234,567"), await fixture.Call("Format", "Number", V.I(1234567)));
        V.Eq(V.S("1,234.50"), await fixture.Call("Format", "Number", V.F(1234.5), V.I(2)));
        V.Eq(V.S("-3"), await fixture.Call("Format", "Number", V.I(-3)));
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        V.Eq(V.S("1.234.567"), await fixture.Call("Format", "Number", V.I(1234567)));
        V.Eq(V.S("1.234,50"), await fixture.Call("Format", "Number", V.F(1234.5), V.I(2)));
    }

    [Fact]
    public async Task PercentFormatsARatio()
    {
        V.Eq(V.S("42%"), await fixture.Call("Format", "Percent", V.F(0.42)));
        V.Eq(V.S("42.5%"), await fixture.Call("Format", "Percent", V.F(0.425), V.I(1)));
        V.Eq(V.S("100%"), await fixture.Call("Format", "Percent", V.I(1)));
        V.Eq(V.S("50%"), await fixture.Call("Format", "Percent", new PercentValue(50)));
    }

    [Fact]
    public async Task RelativeDescribesThePastAndFuture()
    {
        long now = fixture.Current.ToUnixTimeMilliseconds();
        V.Eq(V.S("just now"), await fixture.Call("Format", "Relative", V.I(now - 2000)));
        V.Eq(V.S("30 seconds ago"), await fixture.Call("Format", "Relative", V.I(now - 30_000)));
        V.Eq(V.S("1 minute ago"), await fixture.Call("Format", "Relative", V.I(now - 60_000)));
        V.Eq(V.S("3 minutes ago"), await fixture.Call("Format", "Relative", V.I(now - 180_000)));
        V.Eq(V.S("2 hours ago"), await fixture.Call("Format", "Relative", V.I(now - 2 * 3_600_000)));
        V.Eq(V.S("1 day ago"), await fixture.Call("Format", "Relative", V.I(now - 86_400_000)));
        V.Eq(V.S("2 months ago"), await fixture.Call("Format", "Relative", V.I(now - 65L * 86_400_000)));
        V.Eq(V.S("2 years ago"), await fixture.Call("Format", "Relative", V.I(now - 800L * 86_400_000)));
        V.Eq(V.S("in 2 hours"), await fixture.Call("Format", "Relative", V.I(now + 2 * 3_600_000)));
        V.Eq(V.S("in 1 day"), await fixture.Call("Format", "Relative", V.I(now + 86_400_000)));
    }

    [Fact]
    public async Task CurrencyUsesTheCodeOrTheLocale()
    {
        V.Eq(V.S("$1,234.50"), await fixture.Call("Format", "Currency", V.F(1234.5)));
        V.Eq(V.S("$1,234.50"), await fixture.Call("Format", "Currency", V.F(1234.5), V.S("USD")));
        string euro = ((StringValue)await fixture.Call("Format", "Currency", V.F(1234.5), V.S("EUR"))).Text;
        Assert.Contains("€", euro, StringComparison.Ordinal);
        Assert.Contains("234", euro, StringComparison.Ordinal);
        V.Eq(V.S("1,234.50 XXQ"), await fixture.Call("Format", "Currency", V.F(1234.5), V.S("xxq")));
    }
}
