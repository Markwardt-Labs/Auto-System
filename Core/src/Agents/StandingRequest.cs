namespace Markwardt.AutoSystem;

/// <summary>A request the agent is given again by itself, at a time or when something happens.</summary>
public sealed record StandingRequest
{
    /// <summary>Gets the number that names it.</summary>
    public required int Id { get; init; }

    /// <summary>Gets what the agent is asked to do.</summary>
    public required string Request { get; init; }

    /// <summary>Gets what makes it run, in one of the forms of <see cref="AutoSystem.Trigger.Forms" />.</summary>
    public required string Trigger { get; init; }

    /// <summary>Gets when it was added.</summary>
    public required DateTimeOffset Added { get; init; }

    /// <summary>Gets a value indicating whether it runs.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Gets when it last ran, or null.</summary>
    public DateTimeOffset? LastRun { get; init; }

    /// <summary>Gets the session of the last run, or null.</summary>
    public string? LastSession { get; init; }

    /// <summary>Gets what was seen when it was last looked at, so that only a change makes it run.</summary>
    public string? Seen { get; init; }
}
