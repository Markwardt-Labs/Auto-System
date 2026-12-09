namespace Markwardt.AutoSystem;

/// <summary>Samples process and machine usage from the proc file system.</summary>
public interface IProcessMonitor
{
    /// <summary>Takes a sample; CPU figures cover the time since the previous sample.</summary>
    SystemUsage Sample();
}

/// <inheritdoc />
public sealed class ProcessMonitor(string procRoot = "/proc", long clockTicksPerSecond = 100, long pageSize = 4096) : IProcessMonitor
{
    private readonly Dictionary<int, long> previousTicks = [];
    private long previousTotal;
    private long previousIdle;
    private long previousTimestamp;

    /// <inheritdoc />
    public SystemUsage Sample()
    {
        long now = Stopwatch.GetTimestamp();
        double elapsed = previousTimestamp == 0 ? 0 : (now - previousTimestamp) / (double)Stopwatch.Frequency;
        previousTimestamp = now;

        double cpu = ReadTotalCpu();
        (long used, long total) = ReadMemory();
        List<ProcessUsage> processes = [];
        HashSet<int> seen = [];
        foreach (string directory in Directory.EnumerateDirectories(procRoot))
        {
            if (!int.TryParse(Path.GetFileName(directory), CultureInfo.InvariantCulture, out int pid) || ReadProcess(directory, pid, elapsed) is not ProcessUsage usage)
            {
                continue;
            }

            seen.Add(pid);
            processes.Add(usage);
        }

        foreach (int gone in previousTicks.Keys.Where(pid => !seen.Contains(pid)).ToList())
        {
            previousTicks.Remove(gone);
        }

        return new SystemUsage(cpu, used, total, processes);
    }

    private double ReadTotalCpu()
    {
        string? line = ReadLines(Path.Combine(procRoot, "stat")).FirstOrDefault(l => l.StartsWith("cpu ", StringComparison.Ordinal));
        if (line is null)
        {
            return 0;
        }

        long[] fields = [.. line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(f => long.Parse(f, CultureInfo.InvariantCulture))];
        long total = fields.Sum();
        long idle = fields.Length > 4 ? fields[3] + fields[4] : fields[3];
        double percent = 0;
        if (previousTotal > 0 && total > previousTotal)
        {
            percent = 100.0 * ((total - previousTotal) - (idle - previousIdle)) / (total - previousTotal);
        }

        previousTotal = total;
        previousIdle = idle;
        return Math.Clamp(percent, 0, 100);
    }

    private (long Used, long Total) ReadMemory()
    {
        long total = 0;
        long available = 0;
        foreach (string line in ReadLines(Path.Combine(procRoot, "meminfo")))
        {
            if (line.StartsWith("MemTotal:", StringComparison.Ordinal))
            {
                total = ParseKb(line);
            }
            else if (line.StartsWith("MemAvailable:", StringComparison.Ordinal))
            {
                available = ParseKb(line);
            }
        }

        return (total - available, total);
    }

    private long ParseKb(string line)
        => long.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1], CultureInfo.InvariantCulture) * 1024;

    private ProcessUsage? ReadProcess(string directory, int pid, double elapsed)
    {
        string? stat = ReadLines(Path.Combine(directory, "stat")).FirstOrDefault();
        if (stat is null)
        {
            return null;
        }

        int open = stat.IndexOf('(', StringComparison.Ordinal);
        int close = stat.LastIndexOf(')');
        if (open < 0 || close < open)
        {
            return null;
        }

        string name = stat[(open + 1)..close];
        string[] fields = stat[(close + 2)..].Split(' ');
        if (fields.Length < 22)
        {
            return null;
        }

        long ticks = long.Parse(fields[11], CultureInfo.InvariantCulture) + long.Parse(fields[12], CultureInfo.InvariantCulture);
        long rssPages = long.Parse(fields[21], CultureInfo.InvariantCulture);
        double percent = 0;
        if (elapsed > 0 && previousTicks.TryGetValue(pid, out long before) && ticks >= before)
        {
            percent = 100.0 * (ticks - before) / clockTicksPerSecond / elapsed;
        }

        previousTicks[pid] = ticks;
        return new ProcessUsage(pid, name, percent, Math.Max(0, rssPages) * pageSize);
    }

    private IEnumerable<string> ReadLines(string path)
    {
        try
        {
            return File.ReadAllLines(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
