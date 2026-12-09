namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Process</c> handle returned by <c>Process.Start</c>.
/// </summary>
/// <param name="process">The running process.</param>
/// <param name="resultOf">Converts an outcome to a <c>ProcessResult</c> record.</param>
internal sealed class ProcessValue(IRunningProcess process, Func<ProcessOutcome, ScriptValue> resultOf) : HandleValue
{
    private readonly Lock gate = new();
    private StreamHandle? lines;
    private StreamHandle? errorLines;

    /// <summary>
    /// Gets the observed process.
    /// </summary>
    public IRunningProcess Process { get; } = process;

    /// <inheritdoc />
    public override string TypeName => "Process";

    /// <summary>
    /// Gets the stream of output lines.
    /// </summary>
    public StreamHandle Lines
    {
        get
        {
            lock (gate)
            {
                return lines ??= new StreamHandle(async cancellation => await Process.NextLine(cancellation) is string line ? new StringValue(line) : null, () => ValueTask.CompletedTask);
            }
        }
    }

    /// <summary>
    /// Gets the stream of error output lines.
    /// </summary>
    public StreamHandle ErrorLines
    {
        get
        {
            lock (gate)
            {
                return errorLines ??= new StreamHandle(async cancellation => await Process.NextErrorLine(cancellation) is string line ? new StringValue(line) : null, () => ValueTask.CompletedTask);
            }
        }
    }

    /// <summary>
    /// Waits for the process and returns its result record without collected output.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The <c>ProcessResult</c>.</returns>
    public async ValueTask<ScriptValue> Wait(CancellationToken cancellation = default)
        => resultOf(await Process.Wait(cancellation));
}
