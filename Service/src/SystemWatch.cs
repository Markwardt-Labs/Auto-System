namespace Markwardt.AutoSystem.Service;

/// <summary>What the triggers of standing requests look at on this computer.</summary>
internal interface ISystemWatch
{
    /// <summary>Gets a name of the present start of the computer, different after every start.</summary>
    string BootId { get; }

    /// <summary>Gets the services that are in a failed state.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<string>> FailedUnits(CancellationToken cancellation = default);

    /// <summary>Gets the free part of the system's disk in percent.</summary>
    int FreePercent();

    /// <summary>Gets the file systems of the drives that are there, as their labels and identifiers.</summary>
    IReadOnlyList<string> Drives();

    /// <summary>Gets a value that changes when a file, or a file directly in a folder, changes, comes or goes.</summary>
    /// <param name="path">The file or folder.</param>
    string Stamp(string path);
}

/// <inheritdoc />
/// <param name="runner">Runs programs.</param>
/// <param name="disks">The folder where the system lists the drives.</param>
internal sealed class SystemWatch(IProcessRunner runner, string disks = "/dev/disk") : ISystemWatch
{
    /// <inheritdoc />
    public string BootId
    {
        get
        {
            try
            {
                return File.ReadAllText("/proc/sys/kernel/random/boot_id").Trim();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return string.Empty;
            }
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> FailedUnits(CancellationToken cancellation = default)
    {
        ProcessResult result = await runner.Run("systemctl", ["list-units", "--state=failed", "--plain", "--no-legend", "--no-pager"], cancellation: cancellation);
        return [.. result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()).OfType<string>()];
    }

    /// <inheritdoc />
    public int FreePercent()
    {
        DriveInfo root = new("/");
        return root.TotalSize > 0 ? (int)(root.AvailableFreeSpace * 100 / root.TotalSize) : 100;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Drives()
    {
        List<string> found = [];
        foreach (string folder in (string[])[Path.Combine(disks, "by-label"), Path.Combine(disks, "by-uuid")])
        {
            if (Directory.Exists(folder))
            {
                found.AddRange(Directory.GetFileSystemEntries(folder).Select(Path.GetFileName).OfType<string>().Select(Unescape));
            }
        }

        return found;
    }

    /// <inheritdoc />
    public string Stamp(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                FileInfo file = new(path);
                return $"{file.LastWriteTimeUtc.Ticks}:{file.Length}";
            }

            if (Directory.Exists(path))
            {
                FileSystemInfo[] entries = new DirectoryInfo(path).GetFileSystemInfos();
                string listing = string.Join('\0', entries
                    .OrderBy(entry => entry.Name, StringComparer.Ordinal)
                    .Select(entry => $"{entry.Name}\0{entry.LastWriteTimeUtc.Ticks}\0{(entry is FileInfo file ? file.Length : 0)}"));
                return $"{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(listing)))}:{entries.Length}";
            }

            return "missing";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "unreadable";
        }
    }

    // udev writes what a file name should not hold, such as a space, as \x20.
    private string Unescape(string name)
        => Regex.Replace(name, @"\\x([0-9a-fA-F]{2})", match => ((char)Convert.ToByte(match.Groups[1].Value, 16)).ToString());
}
