namespace Markwardt.AutoSystem;

/// <summary>Network control through NetworkManager's command line client.</summary>
public interface INetworkManager
{
    /// <summary>Lists the network devices.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<NetworkDevice>> Devices(CancellationToken cancellation = default);

    /// <summary>Lists visible Wi-Fi networks, strongest first.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<WifiNetwork>> Scan(CancellationToken cancellation = default);

    /// <summary>Connects to a Wi-Fi network.</summary>
    /// <param name="ssid">The network name.</param>
    /// <param name="password">The password, or null for an open network.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<bool> ConnectWifi(string ssid, string? password, CancellationToken cancellation = default);

    /// <summary>Brings a network device up, for example a wired one whose cable was plugged in later.</summary>
    /// <param name="device">The device name.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<bool> ConnectDevice(string device, CancellationToken cancellation = default);

    /// <summary>Tells whether the machine has full connectivity.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<bool> IsOnline(CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class NetworkManager(IProcessRunner runner) : INetworkManager
{
    internal static string[] Split(string line)
    {
        List<string> fields = [];
        StringBuilder current = new();
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '\\' && i + 1 < line.Length)
            {
                current.Append(line[++i]);
            }
            else if (line[i] == ':')
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(line[i]);
            }
        }

        fields.Add(current.ToString());
        return [.. fields];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<NetworkDevice>> Devices(CancellationToken cancellation = default)
    {
        ProcessResult result = await runner.Run("nmcli", ["-t", "-f", "DEVICE,TYPE,STATE", "device"], null, cancellation);
        if (!result.Succeeded)
        {
            return [];
        }

        return [.. Lines(result.Output).Select(Split).Where(f => f.Length >= 3).Select(f => new NetworkDevice(f[0], f[1], f[2]))];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WifiNetwork>> Scan(CancellationToken cancellation = default)
    {
        ProcessResult result = await runner.Run("nmcli", ["-t", "-f", "IN-USE,SSID,SIGNAL,SECURITY", "device", "wifi", "list", "--rescan", "auto"], null, cancellation);
        if (!result.Succeeded)
        {
            return [];
        }

        return [.. Lines(result.Output).Select(Split).Where(f => f.Length >= 4 && !string.IsNullOrWhiteSpace(f[1]))
            .Select(f => new WifiNetwork(f[1], int.TryParse(f[2], CultureInfo.InvariantCulture, out int signal) ? signal : 0, f[3].Length > 0 && f[3] != "--", f[0] == "*"))
            .GroupBy(n => n.Ssid).Select(g => g.OrderByDescending(n => n.Signal).First()).OrderByDescending(n => n.Signal)];
    }

    /// <inheritdoc />
    public async Task<bool> ConnectWifi(string ssid, string? password, CancellationToken cancellation = default)
    {
        List<string> arguments = ["device", "wifi", "connect", ssid];
        if (!string.IsNullOrEmpty(password))
        {
            arguments.AddRange(["password", password]);
        }

        return (await runner.Run("nmcli", arguments, null, cancellation)).Succeeded;
    }

    /// <inheritdoc />
    public async Task<bool> ConnectDevice(string device, CancellationToken cancellation = default)
        => (await runner.Run("nmcli", ["device", "connect", device], null, cancellation)).Succeeded;

    /// <inheritdoc />
    public async Task<bool> IsOnline(CancellationToken cancellation = default)
    {
        ProcessResult result = await runner.Run("nmcli", ["-t", "-f", "STATE,CONNECTIVITY", "general"], null, cancellation);
        string[] fields = Split(result.Output.Trim());
        return result.Succeeded && fields.Length >= 2 && fields[0] == "connected" && fields[1] is "full" or "unknown";
    }

    private IEnumerable<string> Lines(string text)
        => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
