namespace Markwardt.ControlScript;

/// <summary>
/// An asynchronous sequence of script values that a <c>for</c> loop can iterate and that is closed when the loop ends.
/// </summary>
internal interface IScriptStream
{
    /// <summary>
    /// Reads the next item, suspending until one is available.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The next item, or <see langword="null" /> at the end of the stream.</returns>
    ValueTask<ScriptValue?> Next(CancellationToken cancellation = default);

    /// <summary>
    /// Closes the stream and releases what it holds.
    /// </summary>
    /// <returns>A task that completes when the stream is closed.</returns>
    ValueTask Close();
}
