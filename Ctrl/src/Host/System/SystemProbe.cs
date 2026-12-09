namespace Markwardt.ControlScript;

/// <summary>
/// Reads facts about the machine: memory, processor use, disks, processes, battery and network interfaces.
/// </summary>
internal interface ISystemProbe
{
    /// <summary>
    /// Reads the operating system facts.
    /// </summary>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>A <c>SystemInformation</c> record.</returns>
    ValueTask<ScriptValue> Information(CancellationToken cancellation = default);

    /// <summary>
    /// Reads memory and swap use.
    /// </summary>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>A <c>MemoryInformation</c> record.</returns>
    ValueTask<ScriptValue> Memory(CancellationToken cancellation = default);

    /// <summary>
    /// Measures the processor use since the previous call; the first call samples for 100 milliseconds.
    /// </summary>
    /// <param name="cancellation">Cancels the sampling.</param>
    /// <returns>A fraction from 0 to 1.</returns>
    ValueTask<double> ProcessorUsage(CancellationToken cancellation = default);

    /// <summary>
    /// Lists the mounted disks, leaving out pseudo file systems.
    /// </summary>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>A list of <c>DiskInformation</c> records.</returns>
    ValueTask<ScriptValue> Disks(CancellationToken cancellation = default);

    /// <summary>
    /// Lists the running processes.
    /// </summary>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>A list of <c>ProcessInformation</c> records.</returns>
    ValueTask<ScriptValue> Processes(CancellationToken cancellation = default);

    /// <summary>
    /// Reads the battery.
    /// </summary>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>A <c>BatteryInformation</c> record, or <see langword="null" /> when the machine has no battery.</returns>
    ValueTask<ScriptValue> Battery(CancellationToken cancellation = default);

    /// <summary>
    /// Lists the network interfaces.
    /// </summary>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>A list of <c>NetworkInterfaceInformation</c> records.</returns>
    ValueTask<ScriptValue> NetworkInterfaces(CancellationToken cancellation = default);
}

/// <summary>
/// The probe for Linux, reading <c>/proc</c>, <c>/sys</c> and <c>/etc</c> below a root folder (the real root outside tests).
/// </summary>
/// <param name="root">The folder that stands for <c>/</c>.</param>
/// <param name="clock">The clock, for the sampling pause.</param>
internal sealed class ProcSystemProbe(string root, IClock clock) : ISystemProbe
{
    private readonly string[] pseudoTypes =
    [
        "proc", "sysfs", "devtmpfs", "devpts", "tmpfs", "ramfs", "cgroup", "cgroup2", "securityfs", "debugfs", "tracefs", "configfs", "fusectl", "pstore", "bpf", "mqueue", "hugetlbfs",
        "autofs", "binfmt_misc", "efivarfs", "selinuxfs", "fuse.portal", "fuse.gvfsd-fuse", "nsfs", "squashfs", "rpc_pipefs",
    ];

    private readonly SemaphoreSlim gate = new(1, 1);
    private (long Busy, long Total)? previous;

    private string Under(string relative)
        => Path.Combine(root, relative);

    private async ValueTask<string?> ReadOrNull(string relative, CancellationToken cancellation = default)
    {
        try
        {
            return await File.ReadAllTextAsync(Under(relative), cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private Dictionary<string, long> KeyedNumbers(string text)
    {
        Dictionary<string, long> values = new(StringComparer.Ordinal);
        foreach (string line in text.Split('\n'))
        {
            int colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon < 0)
            {
                continue;
            }

            string number = new([.. line[(colon + 1)..].Trim().TakeWhile(char.IsDigit)]);
            if (long.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out long value))
            {
                values[line[..colon]] = value;
            }
        }

        return values;
    }

    private string Unescape(string field)
        => Regex.Replace(field, @"\\([0-7]{3})", match => ((char)Convert.ToInt32(match.Groups[1].Value, 8)).ToString(), RegexOptions.CultureInvariant);

    private async ValueTask<(long Busy, long Total)> ReadProcessorTimes(CancellationToken cancellation = default)
    {
        string text = await ReadOrNull("proc/stat", cancellation) ?? string.Empty;
        string line = text.Split('\n').FirstOrDefault(candidate => candidate.StartsWith("cpu ", StringComparison.Ordinal)) ?? string.Empty;
        long[] fields = [.. line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(field => long.TryParse(field, NumberStyles.None, CultureInfo.InvariantCulture, out long number) ? number : 0)];
        if (fields.Length < 4)
        {
            return (0, 0);
        }

        long idle = fields[3] + (fields.Length > 4 ? fields[4] : 0);
        long total = fields.Take(8).Sum();
        return (total - idle, total);
    }

    private string UserName(string uid, Dictionary<string, string> users)
        => users.GetValueOrDefault(uid, uid);

    private async ValueTask<Dictionary<string, string>> ReadUsers()
    {
        Dictionary<string, string> users = new(StringComparer.Ordinal);
        string text = await ReadOrNull("etc/passwd") ?? string.Empty;
        foreach (string line in text.Split('\n'))
        {
            string[] parts = line.Split(':');
            if (parts.Length > 2)
            {
                users.TryAdd(parts[2], parts[0]);
            }
        }

        return users;
    }

    private double? ReadNumber(string directory, string name)
    {
        try
        {
            string path = Path.Combine(directory, name);
            return File.Exists(path) && double.TryParse(File.ReadAllText(path).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Information(CancellationToken cancellation = default)
    {
        string release = await ReadOrNull("etc/os-release", cancellation) ?? string.Empty;
        string name = release.Split('\n').Where(line => line.StartsWith("PRETTY_NAME=", StringComparison.Ordinal)).Select(line => line["PRETTY_NAME=".Length..].Trim('"')).FirstOrDefault() ?? "Linux";
        string kernel = (await ReadOrNull("proc/sys/kernel/osrelease", cancellation))?.Trim() ?? Environment.OSVersion.Version.ToString();
        string uptimeText = (await ReadOrNull("proc/uptime", cancellation))?.Split(' ')[0] ?? "0";
        double.TryParse(uptimeText, NumberStyles.Float, CultureInfo.InvariantCulture, out double uptime);
        string locale = Environment.GetEnvironmentVariable("LC_ALL") ?? Environment.GetEnvironmentVariable("LANG") ?? "C";
        int dot = locale.IndexOf('.', StringComparison.Ordinal);
        return HostRecords.SystemInformation.Create([name, kernel, DurationValue.FromNanoseconds(uptime * 1e9), dot > 0 ? locale[..dot] : locale, TimeZoneInfo.Local.Id], []);
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Memory(CancellationToken cancellation = default)
    {
        Dictionary<string, long> values = KeyedNumbers(await ReadOrNull("proc/meminfo", cancellation) ?? string.Empty);
        long total = values.GetValueOrDefault("MemTotal") * 1024;
        long available = values.GetValueOrDefault("MemAvailable", values.GetValueOrDefault("MemFree")) * 1024;
        long swapTotal = values.GetValueOrDefault("SwapTotal") * 1024;
        long swapFree = values.GetValueOrDefault("SwapFree") * 1024;
        return HostRecords.MemoryInformation.Create([total, available, total - available, swapTotal, swapTotal - swapFree], []);
    }

    /// <inheritdoc />
    public async ValueTask<double> ProcessorUsage(CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            (long Busy, long Total) before = previous ?? await ReadProcessorTimes(cancellation);
            if (previous is null)
            {
                await clock.Sleep(TimeSpan.FromMilliseconds(100), cancellation);
            }

            (long Busy, long Total) now = await ReadProcessorTimes(cancellation);
            previous = now;
            long total = now.Total - before.Total;
            return total <= 0 ? 0 : Math.Clamp((double)(now.Busy - before.Busy) / total, 0, 1);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Disks(CancellationToken cancellation = default)
    {
        string text = await ReadOrNull("proc/self/mounts", cancellation) ?? await ReadOrNull("proc/mounts", cancellation) ?? string.Empty;
        List<ScriptValue> disks = [];
        HashSet<string> seen = [];
        foreach (string line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] fields = line.Split(' ');
            if (fields.Length < 3)
            {
                continue;
            }

            string device = Unescape(fields[0]);
            string mount = Unescape(fields[1]);
            string type = fields[2];
            if (pseudoTypes.Contains(type, StringComparer.Ordinal) || !seen.Add(mount) || mount.StartsWith("/proc", StringComparison.Ordinal) || mount.StartsWith("/sys", StringComparison.Ordinal) || mount.StartsWith("/dev/", StringComparison.Ordinal))
            {
                continue;
            }

            try
            {
                DriveInfo drive = new(mount);
                long total = drive.TotalSize;
                if (total <= 0)
                {
                    continue;
                }

                disks.Add(HostRecords.DiskInformation.Create([mount, device, type, total, total - drive.TotalFreeSpace, drive.AvailableFreeSpace], []));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
            }
        }

        return ListValue.Of(disks);
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Processes(CancellationToken cancellation = default)
    {
        Dictionary<string, string> users = await ReadUsers();
        string stat = await ReadOrNull("proc/stat", cancellation) ?? string.Empty;
        long bootTime = stat.Split('\n').Where(line => line.StartsWith("btime ", StringComparison.Ordinal)).Select(line => long.TryParse(line[6..].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out long value) ? value : 0).FirstOrDefault();
        List<ScriptValue> processes = [];
        IEnumerable<string> directories;
        try
        {
            directories = Directory.EnumerateDirectories(Under("proc"));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new ListValue();
        }

        foreach (string directory in directories.OrderBy(path => int.TryParse(Path.GetFileName(path), NumberStyles.None, CultureInfo.InvariantCulture, out int id) ? id : int.MaxValue))
        {
            cancellation.ThrowIfCancellationRequested();
            if (!int.TryParse(Path.GetFileName(directory), NumberStyles.None, CultureInfo.InvariantCulture, out int processId))
            {
                continue;
            }

            string? line = await ReadOrNull($"proc/{processId}/stat", cancellation);
            if (line is null)
            {
                continue;
            }

            int open = line.IndexOf('(', StringComparison.Ordinal);
            int close = line.LastIndexOf(')');
            if (open < 0 || close < open)
            {
                continue;
            }

            string name = line[(open + 1)..close];
            string[] fields = line[(close + 2)..].Split(' ');
            long parent = fields.Length > 1 && long.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out long parsedParent) ? parsedParent : 0;
            long started = fields.Length > 19 && long.TryParse(fields[19], NumberStyles.None, CultureInfo.InvariantCulture, out long ticks) ? ticks : 0;
            Dictionary<string, long> status = KeyedNumbers(await ReadOrNull($"proc/{processId}/status", cancellation) ?? string.Empty);
            string uid = ((await ReadOrNull($"proc/{processId}/status", cancellation)) ?? string.Empty).Split('\n').Where(entry => entry.StartsWith("Uid:", StringComparison.Ordinal)).Select(entry => entry[4..].Trim().Split('\t', ' ')[0]).FirstOrDefault() ?? string.Empty;
            string command = ((await ReadOrNull($"proc/{processId}/cmdline", cancellation)) ?? string.Empty).Replace('\0', ' ').Trim();
            processes.Add(HostRecords.ProcessInformation.Create([processId, parent, name, command.Length == 0 ? $"[{name}]" : command, UserName(uid, users), status.GetValueOrDefault("VmRSS") * 1024, (bootTime * 1000) + (started * 10)], []));
        }

        return ListValue.Of(processes);
    }

    /// <inheritdoc />
    public ValueTask<ScriptValue> Battery(CancellationToken cancellation = default)
    {
        string supplies = Under("sys/class/power_supply");
        if (!Directory.Exists(supplies))
        {
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }

        foreach (string directory in Directory.EnumerateDirectories(supplies).Order(StringComparer.Ordinal))
        {
            string type = File.Exists(Path.Combine(directory, "type")) ? File.ReadAllText(Path.Combine(directory, "type")).Trim() : string.Empty;
            if (type != "Battery")
            {
                continue;
            }

            double? capacity = ReadNumber(directory, "capacity");
            string status = File.Exists(Path.Combine(directory, "status")) ? File.ReadAllText(Path.Combine(directory, "status")).Trim() : string.Empty;
            bool charging = status == "Charging";
            double? seconds = ReadNumber(directory, charging ? "time_to_full_now" : "time_to_empty_now");
            if (seconds is null or <= 0)
            {
                double? now = ReadNumber(directory, "energy_now") ?? ReadNumber(directory, "charge_now");
                double? full = ReadNumber(directory, "energy_full") ?? ReadNumber(directory, "charge_full");
                double? rate = ReadNumber(directory, "power_now") ?? ReadNumber(directory, "current_now");
                if (now is double current && rate is > 0 && status is "Charging" or "Discharging")
                {
                    seconds = charging && full is double maximum ? (maximum - current) / rate * 3600 : current / rate * 3600;
                }
                else
                {
                    seconds = null;
                }
            }

            ScriptValue remaining = seconds is double value and > 0 ? DurationValue.FromNanoseconds(value * 1e9) : NullValue.Instance;
            return ValueTask.FromResult<ScriptValue>(HostRecords.BatteryInformation.Create([Math.Clamp((capacity ?? 0) / 100, 0, 1), charging, remaining], []));
        }

        return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue> NetworkInterfaces(CancellationToken cancellation = default)
    {
        Dictionary<string, (long Received, long Sent)> counters = new(StringComparer.Ordinal);
        foreach (string line in (await ReadOrNull("proc/net/dev", cancellation) ?? string.Empty).Split('\n'))
        {
            int colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon < 0)
            {
                continue;
            }

            string[] fields = line[(colon + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length >= 9 && long.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out long received) && long.TryParse(fields[8], NumberStyles.None, CultureInfo.InvariantCulture, out long sent))
            {
                counters[line[..colon].Trim()] = (received, sent);
            }
        }

        List<ScriptValue> interfaces = [];
        foreach (System.Net.NetworkInformation.NetworkInterface item in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().OrderBy(candidate => candidate.Name, StringComparer.Ordinal))
        {
            (long received, long sent) = counters.GetValueOrDefault(item.Name);
            ListValue addresses = ListValue.Of(item.GetIPProperties().UnicastAddresses.Select(address => (ScriptValue)address.Address.ToString()));
            bool up = item.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up || (item.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback && item.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Unknown);
            interfaces.Add(HostRecords.NetworkInterfaceInformation.Create([item.Name, addresses, up, received, sent], []));
        }

        return ListValue.Of(interfaces);
    }
}
