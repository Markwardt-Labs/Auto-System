namespace Markwardt.AutoSystem;

/// <summary>How the machine is connected to a network.</summary>
public enum NetworkKind
{
    /// <summary>Not connected.</summary>
    None,

    /// <summary>A cable.</summary>
    Ethernet,

    /// <summary>Wi-Fi.</summary>
    Wifi,
}
