namespace Markwardt.AutoSystem;

/// <summary>What the status icons of the overview show.</summary>
/// <param name="Network">How the machine is connected.</param>
/// <param name="NetworkName">The Wi-Fi network name, or empty.</param>
/// <param name="WifiSignal">The Wi-Fi signal strength from 0 to 100.</param>
/// <param name="VolumePercent">The speaker volume from 0 to 100, or null when it cannot be read.</param>
/// <param name="Muted">Whether the sound is muted.</param>
/// <param name="BatteryPercent">The battery charge from 0 to 100, or null for a machine without one.</param>
/// <param name="Charging">Whether the battery is charging or full on mains power.</param>
public sealed record SystemStatus(NetworkKind Network, string NetworkName, int WifiSignal, int? VolumePercent, bool Muted, int? BatteryPercent, bool Charging);
