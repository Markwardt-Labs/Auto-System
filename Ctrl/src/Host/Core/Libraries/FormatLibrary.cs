namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Format</c> namespace: display text for values. Numbers follow the current culture (the user's locale).
/// </summary>
/// <param name="clock">The clock <c>Relative</c> compares with.</param>
internal sealed class FormatLibrary(IClock clock) : IBuiltinLibrary
{
    private readonly string[] byteUnits = ["B", "KB", "MB", "GB", "TB", "PB", "EB"];

    private int Decimals(BoundArguments arguments, int index)
    {
        long decimals = arguments.Integer(index);
        return decimals is >= 0 and <= 15 ? (int)decimals : throw ScriptException.ValueError("The decimals must be from 0 to 15");
    }

    private string Count(long value, string unit)
        => value == 1 ? $"1 {unit}" : $"{value} {unit}s";

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Format";
        registry.FunctionSlot(owner, "Bytes(count, decimals = 1)", "A size in 1024-based units, such as 1.5 GB.", arguments => Bytes(arguments.Number(0), Decimals(arguments, 1)));
        registry.FunctionSlot(owner, "Duration(span)", "The two largest non-zero units, such as 2m 5s.", arguments => FormatDuration(arguments.As<DurationValue>(0)));
        registry.FunctionSlot(owner, "Clock(span)", "A countdown or stopwatch face, such as 25:00 or 1:02:03.", arguments => FormatClock(arguments.As<DurationValue>(0)));
        registry.FunctionSlot(owner, "Number(value, decimals = 0)", "A number with digit grouping.", arguments => arguments.Number(0).ToString("N" + Decimals(arguments, 1), CultureInfo.CurrentCulture));
        registry.FunctionSlot(owner, "Percent(ratio, decimals = 0)", "A ratio as a percentage, such as 42%.", arguments =>
            ((arguments[0] is PercentValue percent ? percent.Value : arguments.Number(0) * 100).ToString("N" + Decimals(arguments, 1), CultureInfo.CurrentCulture)) + "%");
        registry.FunctionSlot(owner, "Relative(unixMilliseconds)", "The time since or until an instant, such as 3 minutes ago.", arguments => Relative(arguments.Number(0)));
        registry.FunctionSlot(owner, "Currency(amount, code = null)", "An amount with the symbol and separators of a currency code or of the user's locale.", arguments => Currency(arguments.Number(0), arguments.OptionalText(1)));
    }

    private string Bytes(double count, int decimals)
    {
        double size = Math.Abs(count);
        int unit = 0;
        while (size >= 1024 && unit < byteUnits.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        string sign = count < 0 ? "-" : string.Empty;
        return unit == 0 ? $"{sign}{size.ToString("N0", CultureInfo.CurrentCulture)} B" : $"{sign}{size.ToString("N" + decimals, CultureInfo.CurrentCulture)} {byteUnits[unit]}";
    }

    private string FormatDuration(DurationValue duration)
    {
        long total = Math.Abs(duration.Nanoseconds) / 1_000_000_000;
        string sign = duration.Nanoseconds < 0 ? "-" : string.Empty;
        if (total == 0)
        {
            long milliseconds = Math.Abs(duration.Nanoseconds) / 1_000_000;
            return milliseconds == 0 ? "0s" : $"{sign}{milliseconds}ms";
        }

        (string Unit, long Value)[] parts = [("d", total / 86400), ("h", total / 3600 % 24), ("m", total / 60 % 60), ("s", total % 60)];
        return sign + string.Join(' ', parts.Where(part => part.Value > 0).Take(2).Select(part => $"{part.Value}{part.Unit}"));
    }

    private string FormatClock(DurationValue duration)
    {
        long total = Math.Abs(duration.Nanoseconds) / 1_000_000_000;
        string sign = duration.Nanoseconds < 0 ? "-" : string.Empty;
        long hours = total / 3600;
        long minutes = total / 60 % 60;
        long seconds = total % 60;
        return hours > 0 ? $"{sign}{hours}:{minutes:00}:{seconds:00}" : $"{sign}{minutes}:{seconds:00}";
    }

    private string Relative(double unixMilliseconds)
    {
        double difference = clock.Now.ToUnixTimeMilliseconds() - unixMilliseconds;
        bool past = difference >= 0;
        long seconds = (long)Math.Abs(difference) / 1000;
        if (seconds < 5)
        {
            return "just now";
        }

        (long Value, string Unit) amount = seconds switch
        {
            < 60 => (seconds, "second"),
            < 3600 => (seconds / 60, "minute"),
            < 86400 => (seconds / 3600, "hour"),
            < 86400 * 30 => (seconds / 86400, "day"),
            < 86400 * 365 => (seconds / (86400 * 30), "month"),
            _ => (seconds / (86400 * 365), "year"),
        };

        return past ? $"{Count(amount.Value, amount.Unit)} ago" : $"in {Count(amount.Value, amount.Unit)}";
    }

    private string Currency(double amount, string? code)
    {
        if (code is null)
        {
            return amount.ToString("C", CultureInfo.CurrentCulture);
        }

        CultureInfo? culture = FindCulture(code.ToUpperInvariant());
        return culture is null ? $"{amount.ToString("N2", CultureInfo.CurrentCulture)} {code.ToUpperInvariant()}" : amount.ToString("C", culture);
    }

    private CultureInfo? FindCulture(string code)
    {
        bool Matches(CultureInfo culture)
        {
            try
            {
                return !culture.IsNeutralCulture && culture.Name.Length > 0 && new RegionInfo(culture.Name).ISOCurrencySymbol == code;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        if (Matches(CultureInfo.CurrentCulture))
        {
            return CultureInfo.CurrentCulture;
        }

        string[] preferred = ["en-US", "en-GB", "de-DE", "fr-FR", "es-ES", "it-IT", "ja-JP", "zh-CN", "en-CA", "en-AU", "pt-BR", "ru-RU", "ko-KR", "de-CH"];
        foreach (string name in preferred)
        {
            CultureInfo culture = CultureInfo.GetCultureInfo(name);
            if (Matches(culture))
            {
                return culture;
            }
        }

        return CultureInfo.GetCultures(CultureTypes.SpecificCultures).FirstOrDefault(Matches);
    }
}
