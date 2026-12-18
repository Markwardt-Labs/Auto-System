namespace Markwardt.AutoSystem;

/// <summary>A parsed trigger of a standing request, such as <c>weekly sun 03:00</c>.</summary>
public sealed record Trigger
{
    /// <summary>Gets the forms a trigger can be written in.</summary>
    public static string Forms => "every 30m (or 2h, 1d), in 20m (once, after that long), at 2026-12-31 15:30 (once, local time), daily 03:00, weekly sun 03:00, boot, service-failed, disk-low 10, drive-added [LABEL], file-changes /path";

    /// <summary>Reads a trigger.</summary>
    /// <param name="text">One of the <see cref="Forms" />.</param>
    /// <exception cref="ArgumentException">The text is none of the forms.</exception>
    public static Trigger Parse(string text)
    {
        string[] words = text.Trim().Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        ArgumentException wrong = new($"'{text}' is not a trigger. The forms are: {Forms}.");
        if (words.Length == 0)
        {
            throw wrong;
        }

        string rest = words.Length > 1 ? text.Trim()[words[0].Length..].Trim() : string.Empty;
        switch (words[0].ToLowerInvariant())
        {
            case "every" or "in" when words.Length == 2 && words[1].Length > 1 && int.TryParse(words[1][..^1], NumberStyles.None, CultureInfo.InvariantCulture, out int count) && count > 0:
                TimeSpan interval = words[1][^1] switch
                {
                    'm' => TimeSpan.FromMinutes(count),
                    'h' => TimeSpan.FromHours(count),
                    'd' => TimeSpan.FromDays(count),
                    _ => throw wrong,
                };
                return new() { Kind = words[0].Equals("in", StringComparison.OrdinalIgnoreCase) ? TriggerKind.Once : TriggerKind.Every, Interval = interval };
            case "at" when words.Length == 3 && DateTime.TryParseExact($"{words[1]} {words[2]}", "yyyy-MM-dd H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime moment):
                return new() { Kind = TriggerKind.Once, Moment = moment };
            case "daily" when words.Length == 2 && TimeOnly.TryParseExact(words[1], "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly time):
                return new() { Kind = TriggerKind.Daily, Time = time };
            case "weekly" when words.Length == 3 && TimeOnly.TryParseExact(words[2], "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly at):
                foreach (DayOfWeek day in Enum.GetValues<DayOfWeek>())
                {
                    if (words[1].Length >= 3 && day.ToString().StartsWith(words[1], StringComparison.OrdinalIgnoreCase))
                    {
                        return new() { Kind = TriggerKind.Weekly, Day = day, Time = at };
                    }
                }

                throw wrong;
            case "boot" when words.Length == 1:
                return new() { Kind = TriggerKind.Boot };
            case "service-failed" when words.Length == 1:
                return new() { Kind = TriggerKind.ServiceFailed };
            case "disk-low" when words.Length == 2 && int.TryParse(words[1].TrimEnd('%'), NumberStyles.None, CultureInfo.InvariantCulture, out int percent) && percent is > 0 and < 100:
                return new() { Kind = TriggerKind.DiskLow, Percent = percent };
            case "drive-added":
                return new() { Kind = TriggerKind.DriveAdded, Argument = rest };
            case "file-changes" when rest.StartsWith('/'):
                return new() { Kind = TriggerKind.FileChanges, Argument = rest };
            default:
                throw wrong;
        }
    }

    /// <summary>Gets the kind.</summary>
    public required TriggerKind Kind { get; init; }

    /// <summary>Gets the time between runs of <see cref="TriggerKind.Every" />, or how long after it was arranged a <see cref="TriggerKind.Once" /> runs.</summary>
    public TimeSpan Interval { get; init; }

    /// <summary>Gets the local date and time at which a <see cref="TriggerKind.Once" /> runs, or null when it runs after <see cref="Interval" />.</summary>
    public DateTime? Moment { get; init; }

    /// <summary>Gets the local time of day of <see cref="TriggerKind.Daily" /> and <see cref="TriggerKind.Weekly" />.</summary>
    public TimeOnly Time { get; init; }

    /// <summary>Gets the day of <see cref="TriggerKind.Weekly" />.</summary>
    public DayOfWeek Day { get; init; }

    /// <summary>Gets the free percentage of <see cref="TriggerKind.DiskLow" />.</summary>
    public int Percent { get; init; }

    /// <summary>Gets the drive label or the path.</summary>
    public string Argument { get; init; } = string.Empty;
}
