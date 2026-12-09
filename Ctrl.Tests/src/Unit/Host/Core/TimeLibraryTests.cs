namespace Markwardt.ControlScript.Tests;

public sealed class TimeLibraryTests
{
    private readonly CoreFixture fixture = new();

    private long Utc(int year, int month, int day, int hour = 0, int minute = 0, int second = 0, int millisecond = 0)
        => new DateTimeOffset(year, month, day, hour, minute, second, millisecond, TimeSpan.Zero).ToUnixTimeMilliseconds();

    [Fact]
    public async Task NowReturnsTimePartsFromTheClock()
    {
        RecordValue parts = (RecordValue)await fixture.Call("Time", "Now");
        Assert.Equal("TimeParts", parts.TypeName);
        V.Eq(V.I(2026), parts.Get("Year"));
        V.Eq(V.I(11), parts.Get("Month"));
        V.Eq(V.I(21), parts.Get("Day"));
        V.Eq(V.I(14), parts.Get("Hour"));
        V.Eq(V.I(30), parts.Get("Minute"));
        V.Eq(V.I(5), parts.Get("Second"));
        V.Eq(V.I(250), parts.Get("Millisecond"));
        Assert.Same(BuiltinEnumerations.Weekday.Member("Saturday"), parts.Get("Weekday"));
    }

    [Fact]
    public async Task NowUsesTheClockTimeZoneUnlessUtcIsRequested()
    {
        CoreFixture berlin = new(timeZone: "Europe/Berlin");
        RecordValue local = (RecordValue)await berlin.Call("Time", "Now");
        RecordValue utc = (RecordValue)await berlin.Call("Time", "Now", V.B(true));
        V.Eq(V.I(15), local.Get("Hour"));
        V.Eq(V.I(14), utc.Get("Hour"));
    }

    [Fact]
    public async Task UnixMillisecondsAndTodayComeFromTheClock()
    {
        V.Eq(V.I(Utc(2026, 11, 21, 14, 30, 5, 250)), await fixture.Call("Time", "UnixMilliseconds"));
        V.Eq(V.I(Utc(2026, 11, 21)), await fixture.Call("Time", "Today"));
        CoreFixture berlin = new(timeZone: "Europe/Berlin");
        V.Eq(V.I(Utc(2026, 11, 20, 23)), await berlin.Call("Time", "Today"));
    }

    [Fact]
    public async Task PartsAndFromPartsRoundTrip()
    {
        long instant = Utc(2026, 2, 28, 23, 59, 58, 999);
        RecordValue parts = (RecordValue)await fixture.Call("Time", "Parts", V.I(instant), V.B(true));
        V.Eq(V.I(28), parts.Get("Day"));
        V.Eq(V.I(999), parts.Get("Millisecond"));
        Assert.Same(BuiltinEnumerations.Weekday.Member("Saturday"), parts.Get("Weekday"));
        V.Eq(V.I(Utc(2026, 2, 28, 23, 59, 58)), await fixture.Call("Time", "FromParts", V.I(2026), V.I(2), V.I(28), V.I(23), V.I(59), V.I(58), V.B(true)));
        V.Eq(V.I(Utc(2026, 3, 1)), await fixture.Call("Time", "FromParts", V.I(2026), V.I(3), V.I(1)));
    }

    [Fact]
    public async Task FromPartsHonorsTheLocalTimeZone()
    {
        CoreFixture berlin = new(timeZone: "Europe/Berlin");
        V.Eq(V.I(Utc(2026, 7, 1, 10)), await berlin.Call("Time", "FromParts", V.I(2026), V.I(7), V.I(1), V.I(12)));
        V.Eq(V.I(Utc(2026, 12, 1, 11)), await berlin.Call("Time", "FromParts", V.I(2026), V.I(12), V.I(1), V.I(12)));
    }

    [Theory]
    [InlineData(2026, 2, 30)]
    [InlineData(2026, 13, 1)]
    [InlineData(2026, 0, 1)]
    [InlineData(0, 1, 1)]
    public async Task FromPartsRejectsInvalidDates(int year, int month, int day)
        => await V.ThrowsTask("ValueError", async () => await fixture.Call("Time", "FromParts", V.I(year), V.I(month), V.I(day)));

    [Fact]
    public async Task FormatUsesTheNamedFormatsIndependentOfLocale()
    {
        long instant = Utc(2026, 11, 21, 14, 30, 5, 250);
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ar-SA");
            V.Eq(V.S("2026-11-21 14:30:05"), await fixture.Call("Time", "Format", V.I(instant)));
            V.Eq(V.S("2026-11-21"), await fixture.Call("Time", "Format", V.I(instant), BuiltinEnumerations.TimeFormat.Member("Date")));
            V.Eq(V.S("14:30:05"), await fixture.Call("Time", "Format", V.I(instant), BuiltinEnumerations.TimeFormat.Member("Time")));
            V.Eq(V.S("2026-11-21_14-30-05"), await fixture.Call("Time", "Format", V.I(instant), BuiltinEnumerations.TimeFormat.Member("FileName")));
            V.Eq(V.S("2026-11-21T14:30:05.250Z"), await fixture.Call("Time", "Format", V.I(instant), BuiltinEnumerations.TimeFormat.Member("Iso8601")));
            V.Eq(V.S("Sat, 21 Nov 2026 14:30:05 GMT"), await fixture.Call("Time", "Format", V.I(instant), BuiltinEnumerations.TimeFormat.Member("Rfc1123")));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public async Task FormatWithAPatternOverridesTheFormat()
    {
        long instant = Utc(2026, 11, 21, 14, 30, 5);
        V.Eq(V.S("2026-11"), await fixture.Call("Time", "Format", V.I(instant), BuiltinEnumerations.TimeFormat.Member("Date"), V.S("yyyy-MM")));
        V.Eq(V.S("30"), await fixture.Call("Time", "Format", V.I(instant), BuiltinEnumerations.TimeFormat.Member("Date"), V.S("mm")));
        V.Eq(V.S("Saturday, November 21"), await fixture.Call("Time", "Format", V.I(instant), BuiltinEnumerations.TimeFormat.Member("Date"), V.S("dddd, MMMM d")));
    }

    [Fact]
    public async Task FormatAcceptsTimePartsRecordsAndLocalTime()
    {
        CoreFixture berlin = new(timeZone: "Europe/Berlin");
        ScriptValue parts = await berlin.Call("Time", "Parts", V.I(Utc(2026, 7, 1, 10)));
        V.Eq(V.S("2026-07-01 12:00:00"), await berlin.Call("Time", "Format", parts));
        V.Eq(V.S("2026-07-01 12:00:00"), await berlin.Call("Time", "Format", V.I(Utc(2026, 7, 1, 10))));
        V.Eq(V.S("2026-07-01T12:00:00.000+02:00"), await berlin.Call("Time", "Format", V.I(Utc(2026, 7, 1, 10)), BuiltinEnumerations.TimeFormat.Member("Iso8601")));
        V.Eq(V.S("2026-07-01 10:00:00"), await berlin.Call("Time", "Format", V.I(Utc(2026, 7, 1, 10)), BuiltinEnumerations.TimeFormat.Member("DateTime"), V.Null, V.B(true)));
        await V.ThrowsTask("TypeError", async () => await berlin.Call("Time", "Format", V.S("x")));
    }

    [Fact]
    public async Task ParseReadsIsoDatesAndDateTimes()
    {
        V.Eq(V.I(Utc(2026, 11, 21)), await fixture.Call("Time", "Parse", V.S("2026-11-21")));
        V.Eq(V.I(Utc(2026, 11, 21, 14, 30, 5)), await fixture.Call("Time", "Parse", V.S("2026-11-21T14:30:05")));
        V.Eq(V.I(Utc(2026, 11, 21, 14, 30)), await fixture.Call("Time", "Parse", V.S("2026-11-21 14:30")));
        V.Eq(V.I(Utc(2026, 11, 21, 14, 30, 5, 120)), await fixture.Call("Time", "Parse", V.S("2026-11-21T14:30:05.12Z")));
        V.Eq(V.I(Utc(2026, 11, 21, 13, 30, 5)), await fixture.Call("Time", "Parse", V.S("2026-11-21T14:30:05+01:00")));
    }

    [Fact]
    public async Task ParseIsLocalUnlessUtcIsRequested()
    {
        CoreFixture berlin = new(timeZone: "Europe/Berlin");
        V.Eq(V.I(Utc(2026, 11, 21, 13, 30, 5)), await berlin.Call("Time", "Parse", V.S("2026-11-21T14:30:05")));
        V.Eq(V.I(Utc(2026, 11, 21, 14, 30, 5)), await berlin.Call("Time", "Parse", V.S("2026-11-21T14:30:05"), BuiltinEnumerations.TimeFormat.Member("Iso8601"), V.Null, V.B(true)));
        V.Eq(V.I(Utc(2026, 11, 21, 14, 30, 5)), await berlin.Call("Time", "Parse", V.S("2026-11-21T14:30:05Z")));
    }

    [Fact]
    public async Task ParseOtherFormatsAndPatterns()
    {
        TimeFormatCase[] cases =
        [
            new("Date", "2026-11-21", Utc(2026, 11, 21)),
            new("DateTime", "2026-11-21 14:30:05", Utc(2026, 11, 21, 14, 30, 5)),
            new("FileName", "2026-11-21_14-30-05", Utc(2026, 11, 21, 14, 30, 5)),
            new("Rfc1123", "Sat, 21 Nov 2026 14:30:05 GMT", Utc(2026, 11, 21, 14, 30, 5)),
            new("Time", "14:30:05", Utc(1970, 1, 1, 14, 30, 5)),
        ];
        foreach (TimeFormatCase item in cases)
        {
            V.Eq(V.I(item.Expected), await fixture.Call("Time", "Parse", V.S(item.Text), BuiltinEnumerations.TimeFormat.Member(item.Format)));
        }

        V.Eq(V.I(Utc(2026, 11, 21)), await fixture.Call("Time", "Parse", V.S("21/11/2026"), BuiltinEnumerations.TimeFormat.Member("Iso8601"), V.S("dd/MM/yyyy")));
    }

    [Theory]
    [InlineData("2026-02-30")]
    [InlineData("2026-13-01")]
    [InlineData("tomorrow")]
    [InlineData("")]
    [InlineData("Feb 3 2026")]
    [InlineData("2026-11-21T25:00")]
    public async Task ParseThrowsParseErrorForInvalidText(string text)
        => await V.ThrowsTask("ParseError", async () => await fixture.Call("Time", "Parse", V.S(text)));

    [Fact]
    public async Task FormatAndParseRoundTrip()
    {
        long instant = Utc(2026, 11, 21, 14, 30, 5);
        V.Eq(V.I(instant), await fixture.Call("Time", "Parse", await fixture.Call("Time", "Format", V.I(instant), BuiltinEnumerations.TimeFormat.Member("DateTime")), BuiltinEnumerations.TimeFormat.Member("DateTime")));
        V.Eq(V.I(instant + 250), await fixture.Call("Time", "Parse", await fixture.Call("Time", "Format", V.I(instant + 250), BuiltinEnumerations.TimeFormat.Member("Iso8601"))));
    }

    [Fact]
    public async Task StartOfDayAndStartOfMonthAreLocal()
    {
        long instant = Utc(2026, 11, 21, 14, 30, 5);
        V.Eq(V.I(Utc(2026, 11, 21)), await fixture.Call("Time", "StartOfDay", V.I(instant)));
        V.Eq(V.I(Utc(2026, 11, 1)), await fixture.Call("Time", "StartOfMonth", V.I(instant)));
        CoreFixture berlin = new(timeZone: "Europe/Berlin");
        V.Eq(V.I(Utc(2026, 11, 20, 23)), await berlin.Call("Time", "StartOfDay", V.I(instant)));
        V.Eq(V.I(Utc(2026, 10, 31, 23)), await berlin.Call("Time", "StartOfMonth", V.I(instant)));
    }

    [Fact]
    public async Task AddMonthsClampsTheDay()
    {
        V.Eq(V.I(Utc(2026, 2, 28, 10)), await fixture.Call("Time", "AddMonths", V.I(Utc(2026, 1, 31, 10)), V.I(1)));
        V.Eq(V.I(Utc(2028, 2, 29, 10)), await fixture.Call("Time", "AddMonths", V.I(Utc(2028, 1, 31, 10)), V.I(1)));
        V.Eq(V.I(Utc(2025, 12, 15)), await fixture.Call("Time", "AddMonths", V.I(Utc(2026, 1, 15)), V.I(-1)));
        V.Eq(V.I(Utc(2027, 1, 15)), await fixture.Call("Time", "AddMonths", V.I(Utc(2026, 1, 15)), V.I(12)));
    }

    [Fact]
    public async Task AddAndDifferenceWorkWithDurations()
    {
        long start = Utc(2026, 11, 21);
        V.Eq(V.I(start + 90_000), await fixture.Call("Time", "Add", V.I(start), V.Sec(90)));
        V.Eq(V.I(start - 1), await fixture.Call("Time", "Add", V.I(start), V.Ms(-1)));
        V.Eq(V.Sec(3600), await fixture.Call("Time", "Difference", V.I(start), V.I(start + 3_600_000)));
        V.Eq(V.Sec(-1), await fixture.Call("Time", "Difference", V.I(start + 1000), V.I(start)));
        V.Eq(V.Ms(1500), await fixture.Call("Time", "Duration", V.I(1500)));
    }

    [Fact]
    public async Task SleepDelegatesToTheClockAndSuspends()
    {
        V.Eq(V.Null, await fixture.Call("Time", "Sleep", V.Sec(2)));
        fixture.Clock.Verify(clock => clock.Sleep(TimeSpan.FromSeconds(2), It.IsAny<CancellationToken>()), Times.Once);
        Assert.True(fixture.Registry.FindFunction("Time", "Sleep")!.Suspends);
        Assert.False(fixture.Registry.FindFunction("Time", "Now")!.Suspends);
    }

    [Fact]
    public async Task MonotonicComesFromTheClock()
        => V.Eq(V.Sec(42), await fixture.Call("Time", "Monotonic"));

    [Fact]
    public async Task OutOfRangeInstantsAreValueErrors()
        => await V.ThrowsTask("ValueError", async () => await fixture.Call("Time", "Parts", V.I(long.MaxValue)));

    private sealed record TimeFormatCase(string Format, string Text, long Expected);
}
