namespace Markwardt.AutoSystem;

/// <summary>What makes a standing request run.</summary>
public enum TriggerKind
{
    /// <summary>Again and again, a fixed time apart.</summary>
    Every,

    /// <summary>Once a day at a time.</summary>
    Daily,

    /// <summary>Once a week on a day at a time.</summary>
    Weekly,

    /// <summary>At each start of the computer.</summary>
    Boot,

    /// <summary>When a system service fails.</summary>
    ServiceFailed,

    /// <summary>When the free space of the disk falls below a percentage.</summary>
    DiskLow,

    /// <summary>When a drive is plugged in.</summary>
    DriveAdded,

    /// <summary>When a file or folder changes.</summary>
    FileChanges,
}

/// <summary>A parsed trigger of a standing request, such as <c>weekly sun 03:00</c>.</summary>
public sealed record Trigger
{
    /// <summary>Gets the forms a trigger can be written in.</summary>
    public static string Forms => "every 30m (or 2h, 1d), daily 03:00, weekly sun 03:00, boot, service-failed, disk-low 10, drive-added [LABEL], file-changes /path";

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
            case "every" when words.Length == 2 && words[1].Length > 1 && int.TryParse(words[1][..^1], NumberStyles.None, CultureInfo.InvariantCulture, out int count) && count > 0:
                TimeSpan interval = words[1][^1] switch
                {
                    'm' => TimeSpan.FromMinutes(count),
                    'h' => TimeSpan.FromHours(count),
                    'd' => TimeSpan.FromDays(count),
                    _ => throw wrong,
                };
                return new() { Kind = TriggerKind.Every, Interval = interval };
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

    /// <summary>Gets the time between runs of <see cref="TriggerKind.Every" />.</summary>
    public TimeSpan Interval { get; init; }

    /// <summary>Gets the local time of day of <see cref="TriggerKind.Daily" /> and <see cref="TriggerKind.Weekly" />.</summary>
    public TimeOnly Time { get; init; }

    /// <summary>Gets the day of <see cref="TriggerKind.Weekly" />.</summary>
    public DayOfWeek Day { get; init; }

    /// <summary>Gets the free percentage of <see cref="TriggerKind.DiskLow" />.</summary>
    public int Percent { get; init; }

    /// <summary>Gets the drive label or the path.</summary>
    public string Argument { get; init; } = string.Empty;
}
