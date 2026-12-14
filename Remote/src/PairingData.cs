namespace Markwardt.AutoSystem.Remote;

/// <summary>What the pairing keeps in its file.</summary>
internal sealed record PairingData
{
    /// <summary>Gets or sets the hash of the pending code, or null when none is pending.</summary>
    public string? Code { get; set; }

    /// <summary>Gets or sets when the code stops being valid, in seconds since 1970.</summary>
    public long Expires { get; set; }

    /// <summary>Gets or sets how many wrong codes were tried.</summary>
    public int Failures { get; set; }

    /// <summary>Gets the paired devices, oldest first.</summary>
    public List<PairedDevice> Devices { get; init; } = [];
}
