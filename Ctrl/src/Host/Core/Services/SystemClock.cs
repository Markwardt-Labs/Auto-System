namespace Markwardt.ControlScript;

/// <summary>
/// The real clock.
/// </summary>
internal sealed class SystemClock : IClock
{
    private readonly long start = System.Diagnostics.Stopwatch.GetTimestamp();

    /// <inheritdoc />
    public DateTimeOffset Now => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZone);

    /// <inheritdoc />
    public TimeSpan Monotonic => System.Diagnostics.Stopwatch.GetElapsedTime(start);

    /// <inheritdoc />
    public TimeZoneInfo TimeZone => TimeZoneInfo.Local;

    /// <inheritdoc />
    public async ValueTask Sleep(TimeSpan duration, CancellationToken cancellation = default)
        => await Task.Delay(duration, cancellation);
}
