namespace Markwardt.AutoSystem;

/// <summary>A network device.</summary>
/// <param name="Name">The interface name.</param>
/// <param name="Type">The device type, such as ethernet or wifi.</param>
/// <param name="State">The NetworkManager state, such as connected or unavailable.</param>
public sealed record NetworkDevice(string Name, string Type, string State);
