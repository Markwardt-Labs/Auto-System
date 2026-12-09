namespace Markwardt.AutoSystem;

/// <summary>A visible Wi-Fi network.</summary>
/// <param name="Ssid">The network name.</param>
/// <param name="Signal">The signal strength from 0 to 100.</param>
/// <param name="Secured">Whether the network needs a password.</param>
/// <param name="InUse">Whether the machine is connected to it.</param>
public sealed record WifiNetwork(string Ssid, int Signal, bool Secured, bool InUse);
