namespace Markwardt.ControlScript;

/// <summary>
/// Where <c>Print</c> writes: a <c>Print</c> level entry of the calling instance's log, and its terminal's standard output when one is attached.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="sink">The log sink.</param>
/// <param name="clock">The clock.</param>
internal sealed class LogSinkOutput(IInstanceContextAccessor accessor, ILogSink sink, IClock clock) : IOutput
{
    /// <inheritdoc />
    public async ValueTask Print(string line, CancellationToken cancellation = default)
        => await sink.Write(new LogEntry { Time = clock.Now, Instance = accessor.Current.Name, Level = "Print", Message = line }, cancellation);
}
