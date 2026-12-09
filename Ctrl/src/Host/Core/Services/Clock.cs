namespace Markwardt.ControlScript;

/// <summary>
/// The source of time for timers, <c>Time</c> and <c>Format.Relative</c>; tests substitute a virtual clock.
/// </summary>
internal interface IClock
{
    /// <summary>
    /// Gets the current instant with the offset of <see cref="TimeZone"/>.
    /// </summary>
    DateTimeOffset Now { get; }

    /// <summary>
    /// Gets a monotonic time since an arbitrary start, for measuring elapsed time.
    /// </summary>
    TimeSpan Monotonic { get; }

    /// <summary>
    /// Gets the time zone local times are computed in.
    /// </summary>
    TimeZoneInfo TimeZone { get; }

    /// <summary>
    /// Waits for a length of time.
    /// </summary>
    /// <param name="duration">The length of time.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing when the time has passed.</returns>
    ValueTask Sleep(TimeSpan duration, CancellationToken cancellation = default);
}
