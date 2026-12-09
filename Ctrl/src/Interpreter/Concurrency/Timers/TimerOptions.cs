namespace Markwardt.ControlScript;

/// <summary>
/// The declaration of a <c>timer</c> entity.
/// </summary>
internal sealed record TimerOptions
{
    /// <summary>
    /// Gets the timer name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the time between ticks (<c>every</c>) or until the single tick (<c>after</c>).
    /// </summary>
    public required TimeSpan Interval { get; init; }

    /// <summary>
    /// Gets whether the timer repeats (<c>every</c>) instead of firing once (<c>after</c>).
    /// </summary>
    public bool Repeats { get; init; } = true;

    /// <summary>
    /// Gets whether the timer starts stopped (<c>paused</c>); <see cref="ITimerController.Launch"/> then leaves it stopped.
    /// </summary>
    public bool Paused { get; init; }
}
