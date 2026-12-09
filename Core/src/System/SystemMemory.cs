namespace Markwardt.AutoSystem;

/// <summary>Tells how much memory the computer has.</summary>
public interface ISystemMemory
{
    /// <summary>Gets the total memory in bytes, or 0 when it cannot be read.</summary>
    long TotalBytes { get; }
}

/// <inheritdoc />
public sealed class SystemMemory(string meminfoPath = "/proc/meminfo") : ISystemMemory
{
    /// <inheritdoc />
    public long TotalBytes
    {
        get
        {
            if (!File.Exists(meminfoPath))
            {
                return 0;
            }

            Match match = Regex.Match(File.ReadAllText(meminfoPath), @"^MemTotal:\s+(\d+)\s*kB", RegexOptions.Multiline);
            return match.Success ? long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) * 1024 : 0;
        }
    }
}
