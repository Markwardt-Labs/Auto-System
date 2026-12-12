namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Time</c> namespace. Instants are Unix milliseconds; local time uses the clock's time zone, and formatting never depends on the locale.
/// </summary>
/// <param name="clock">The clock.</param>
internal sealed class TimeLibrary(IClock clock) : IBuiltinLibrary
{
    private readonly Regex iso = new(@"^\d{4}-\d{2}-\d{2}([T ]\d{2}:\d{2}(:\d{2}(\.\d+)?)?(Z|[+-]\d{2}(:?\d{2})?)?)?$", RegexOptions.CultureInvariant);

    private ScriptValue Checked(Func<ScriptValue> body)
    {
        try
        {
            return body();
        }
        catch (OverflowException)
        {
            throw ScriptException.ArithmeticError("The time is out of range");
        }
    }

    private string PatternOf(EnumerationMember format)
        => format.Name switch
        {
            "Date" => "yyyy-MM-dd",
            "Time" => "HH:mm:ss",
            "DateTime" => "yyyy-MM-dd HH:mm:ss",
            "FileName" => "yyyy-MM-dd_HH-mm-ss",
            "Rfc1123" => "ddd, dd MMM yyyy HH:mm:ss 'GMT'",
            _ => "yyyy-MM-ddTHH:mm:ss.fff",
        };

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Time";
        registry.FunctionSlot(owner, "Now(useUtc = false)", "The current time as a TimeParts record.", arguments => Parts(clock.Now.ToUnixTimeMilliseconds(), arguments.Condition(0)));
        registry.FunctionSlot(owner, "Parts(unixMilliseconds, useUtc = false)", "The breakdown of an instant.", arguments => Parts(Milliseconds(arguments, 0), arguments.Condition(1)));
        registry.FunctionSlot(owner, "FromParts(year, month, day, hour = 0, minute = 0, second = 0, useUtc = false)", "Unix milliseconds from calendar parts; months and days start at 1.", arguments =>
            FromParts(arguments.Integer(0), arguments.Integer(1), arguments.Integer(2), arguments.Integer(3), arguments.Integer(4), arguments.Integer(5), 0, arguments.Condition(6)));
        registry.FunctionSlot(owner, "UnixMilliseconds()", "The current Unix time in milliseconds.", _ => clock.Now.ToUnixTimeMilliseconds());
        registry.FunctionSlot(owner, "Today()", "The first instant of the current local day.", _ => StartOfDay(clock.Now.ToUnixTimeMilliseconds()));
        registry.FunctionTaskSlot(owner, "Sleep(duration)", "Suspends for the duration.", async (arguments, cancellation) =>
        {
            await clock.Sleep(arguments.As<DurationValue>(0).ToTimeSpan(), cancellation);
            return NullValue.Instance;
        }, true);
        registry.FunctionSlot(owner, "Monotonic()", "A duration since an arbitrary start, for measuring elapsed time.", _ => DurationValue.FromTimeSpan(clock.Monotonic));
        registry.FunctionSlot(owner, "Add(unixMilliseconds, span)", "The instant moved by a duration.", arguments => Checked(() => checked(Milliseconds(arguments, 0) + (arguments.As<DurationValue>(1).Nanoseconds / 1_000_000))));
        registry.FunctionSlot(owner, "Difference(start, end)", "The duration from start to end.", arguments => Checked(() => DurationValue.FromNanoseconds((double)(Milliseconds(arguments, 1) - Milliseconds(arguments, 0)) * 1_000_000)));
        registry.Function(owner, "Format(unixMilliseconds, format: TimeFormat = TimeFormat.DateTime, pattern = null, useUtc = false)", "Formats an instant with a TimeFormat or a .NET custom date pattern.", Format);
        registry.Function(owner, "Parse(text, format: TimeFormat = TimeFormat.Iso8601, pattern = null, useUtc = false)", "Parses text to Unix milliseconds; throws ParseError for invalid dates.", Parse);
        registry.FunctionSlot(owner, "StartOfDay(unixMilliseconds)", "The first instant of the local day.", arguments => StartOfDay(Milliseconds(arguments, 0)));
        registry.FunctionSlot(owner, "StartOfMonth(unixMilliseconds)", "The first instant of the local month.", arguments =>
        {
            DateTime local = Local(Milliseconds(arguments, 0)).DateTime;
            return FromLocal(new DateTime(local.Year, local.Month, 1, 0, 0, 0, DateTimeKind.Unspecified));
        });
        registry.FunctionSlot(owner, "AddMonths(unixMilliseconds, months)", "Moves by whole calendar months, clamping the day.", arguments =>
        {
            DateTime local = Local(Milliseconds(arguments, 0)).DateTime;
            try
            {
                return FromLocal(local.AddMonths((int)Math.Clamp(arguments.Integer(1), int.MinValue, int.MaxValue)));
            }
            catch (ArgumentOutOfRangeException)
            {
                throw ScriptException.ValueError("The date is out of range");
            }
        });
        registry.FunctionSlot(owner, "Duration(milliseconds)", "A duration from milliseconds.", arguments => Checked(() => DurationValue.FromNanoseconds(arguments.Number(0) * 1_000_000)));
    }

    private long Milliseconds(BoundArguments arguments, int index)
        => arguments[index] switch
        {
            IntegerValue integer => integer.Value,
            NumberValue number when double.IsFinite(number.Value) => (long)Math.Floor(number.Value),
            RecordValue record when ReferenceEquals(record.Type, BuiltinRecords.TimeParts) => FromParts(Field(record, "Year"), Field(record, "Month"), Field(record, "Day"), Field(record, "Hour"), Field(record, "Minute"), Field(record, "Second"), Field(record, "Millisecond"), false),
            _ => throw arguments.Mismatch(index, "Unix milliseconds or a TimeParts record"),
        };

    private long Field(RecordValue record, string name)
        => ((IntegerValue)record.Get(name)).Value;

    private DateTimeOffset At(long milliseconds, bool useUtc)
    {
        try
        {
            DateTimeOffset utc = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
            return useUtc ? utc : TimeZoneInfo.ConvertTime(utc, clock.TimeZone);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw ScriptException.ValueError($"{milliseconds} is not a valid time in Unix milliseconds");
        }
    }

    private DateTimeOffset Local(long milliseconds)
        => At(milliseconds, false);

    private long FromLocal(DateTime unspecified)
        => new DateTimeOffset(unspecified, clock.TimeZone.GetUtcOffset(unspecified)).ToUnixTimeMilliseconds();

    private ScriptValue StartOfDay(long milliseconds)
        => FromLocal(Local(milliseconds).Date);

    private RecordValue Parts(long milliseconds, bool useUtc)
    {
        DateTimeOffset moment = At(milliseconds, useUtc);
        return BuiltinRecords.TimeParts.Create(
            [new IntegerValue(moment.Year), new IntegerValue(moment.Month), new IntegerValue(moment.Day), new IntegerValue(moment.Hour), new IntegerValue(moment.Minute), new IntegerValue(moment.Second), new IntegerValue(moment.Millisecond), BuiltinEnumerations.Weekday.Members[(int)moment.DayOfWeek]],
            []);
    }

    private long FromParts(long year, long month, long day, long hour, long minute, long second, long millisecond, bool useUtc)
    {
        try
        {
            DateTime date = new((int)year, (int)month, (int)day, (int)hour, (int)minute, (int)second, (int)millisecond, DateTimeKind.Unspecified);
            return useUtc ? new DateTimeOffset(date, TimeSpan.Zero).ToUnixTimeMilliseconds() : FromLocal(date);
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or ArgumentException or OverflowException)
        {
            throw ScriptException.ValueError($"{year}-{month}-{day} {hour}:{minute}:{second} is not a valid date and time");
        }
    }

    private ScriptValue Format(BoundArguments arguments)
    {
        bool useUtc = arguments.Condition(3);
        DateTimeOffset moment = At(arguments[0] is RecordValue ? Milliseconds(arguments, 0, useUtc) : Milliseconds(arguments, 0), useUtc);
        EnumerationMember format = arguments.Member(1, BuiltinEnumerations.TimeFormat);
        string? pattern = arguments.OptionalText(2);
        try
        {
            if (pattern is not null)
            {
                return new TextValue(moment.ToString(pattern, CultureInfo.InvariantCulture));
            }

            switch (format.Name)
            {
                case "Iso8601":
                    return new TextValue(moment.ToString("yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture) + (moment.Offset == TimeSpan.Zero ? "Z" : moment.ToString("zzz", CultureInfo.InvariantCulture)));
                case "Rfc1123":
                    return new TextValue(moment.ToUniversalTime().ToString(PatternOf(format), CultureInfo.InvariantCulture));
                default:
                    return new TextValue(moment.ToString(PatternOf(format), CultureInfo.InvariantCulture));
            }
        }
        catch (FormatException)
        {
            throw ScriptException.ValueError($"'{pattern}' is not a valid date pattern");
        }
    }

    private long Milliseconds(BoundArguments arguments, int index, bool useUtc)
    {
        RecordValue record = arguments.As<RecordValue>(index);
        return FromParts(Field(record, "Year"), Field(record, "Month"), Field(record, "Day"), Field(record, "Hour"), Field(record, "Minute"), Field(record, "Second"), Field(record, "Millisecond"), useUtc);
    }

    private ScriptValue Parse(BoundArguments arguments)
    {
        string text = arguments.Text(0).Trim();
        EnumerationMember format = arguments.Member(1, BuiltinEnumerations.TimeFormat);
        string? pattern = arguments.OptionalText(2);
        bool useUtc = arguments.Condition(3);
        DateTime parsed;
        bool success;
        if (pattern is not null)
        {
            success = DateTime.TryParseExact(text, pattern, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out parsed);
        }
        else if (format.Name == "Iso8601")
        {
            success = iso.IsMatch(text) & DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out parsed);
            if (!success)
            {
                parsed = default;
            }
        }
        else if (format.Name == "Rfc1123")
        {
            success = DateTime.TryParseExact(text, "r", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out parsed);
        }
        else
        {
            success = DateTime.TryParseExact(text, PatternOf(format), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out parsed);
            if (success && format.Name == "Time")
            {
                parsed = new DateTime(1970, 1, 1, parsed.Hour, parsed.Minute, parsed.Second, DateTimeKind.Unspecified);
            }
        }

        if (!success)
        {
            throw ScriptException.ParseError($"'{text}' is not a valid {(pattern is null ? format.Name : pattern)} date");
        }

        return parsed.Kind switch
        {
            DateTimeKind.Utc => new DateTimeOffset(parsed, TimeSpan.Zero).ToUnixTimeMilliseconds(),
            DateTimeKind.Local => new DateTimeOffset(parsed).ToUnixTimeMilliseconds(),
            _ => useUtc ? new DateTimeOffset(parsed, TimeSpan.Zero).ToUnixTimeMilliseconds() : FromLocal(parsed),
        };
    }
}
