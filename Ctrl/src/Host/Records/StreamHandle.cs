namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Stream</c> handle: an asynchronous sequence of script values (process output lines, file changes, store changes, battery readings) that a <c>for</c> loop iterates.
/// </summary>
/// <param name="next">Produces the next item, or <see langword="null" /> at the end.</param>
/// <param name="close">Releases what the stream holds.</param>
internal sealed class StreamHandle(Func<CancellationToken, ValueTask<ScriptValue?>> next, Func<ValueTask> close) : HandleValue, IScriptStream
{
    private int closed;

    /// <inheritdoc />
    public override string TypeName => "Stream";

    /// <inheritdoc />
    public async ValueTask<ScriptValue?> Next(CancellationToken cancellation = default)
        => Volatile.Read(ref closed) == 1 ? null : await next(cancellation);

    /// <inheritdoc />
    public async ValueTask Close()
    {
        if (Interlocked.Exchange(ref closed, 1) == 0)
        {
            await close();
        }
    }
}
