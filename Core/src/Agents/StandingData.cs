namespace Markwardt.AutoSystem;

/// <summary>The stored standing requests.</summary>
public sealed record StandingData
{
    /// <summary>Gets or sets the highest number given so far.</summary>
    public int Next { get; set; }

    /// <summary>Gets or sets the requests.</summary>
    public List<StandingRequest> Requests { get; set; } = [];
}
