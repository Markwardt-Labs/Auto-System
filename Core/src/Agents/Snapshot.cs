namespace Markwardt.AutoSystem;

/// <summary>The state of the system as it was saved before large work.</summary>
public sealed record Snapshot
{
    /// <summary>Gets the name of the snapshot.</summary>
    public required string Id { get; init; }

    /// <summary>Gets when it was taken.</summary>
    public required DateTimeOffset Taken { get; init; }

    /// <summary>Gets what it was taken before.</summary>
    public required string Label { get; init; }

    /// <summary>Gets the session that was about to work, or null.</summary>
    public string? Session { get; init; }
}
