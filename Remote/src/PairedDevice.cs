namespace Markwardt.AutoSystem.Remote;

/// <summary>A paired device.</summary>
internal sealed record PairedDevice
{
    /// <summary>Gets what the device calls itself.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the hash of its token.</summary>
    public required string Hash { get; init; }
}
