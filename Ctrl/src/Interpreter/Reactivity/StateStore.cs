namespace Markwardt.ControlScript;

/// <summary>
/// The storage behind a <c>state</c> declared <c>persisted</c>, <c>shared</c> or <c>secret</c>. The host layer implements it; the reactive layer only defines it.
/// </summary>
internal interface IStateStore
{
    /// <summary>
    /// Reads a stored value.
    /// </summary>
    /// <param name="key">What to read; a store falls back to <see cref="StateKey.FormerKey"/> when there is no value under the key.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>The value, or <see langword="null" /> when nothing is stored.</returns>
    ValueTask<ScriptValue?> Load(StateKey key, CancellationToken cancellation = default);

    /// <summary>
    /// Writes a value; implementations batch writes (at most one per 500 milliseconds for persisted states).
    /// </summary>
    /// <param name="key">Where to write.</param>
    /// <param name="value">The value.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>A task completing when the write was accepted.</returns>
    ValueTask Save(StateKey key, ScriptValue value, CancellationToken cancellation = default);

    /// <summary>
    /// Keeps a stored value that could not be converted under a <c>rejected</c> entry and logs why.
    /// </summary>
    /// <param name="key">The state.</param>
    /// <param name="value">The stored value that was rejected.</param>
    /// <param name="reason">Why it was rejected.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>A task completing when the entry was recorded.</returns>
    ValueTask Reject(StateKey key, ScriptValue value, string reason, CancellationToken cancellation = default);

    /// <summary>
    /// Watches a key for writes made elsewhere (shared states written by another script).
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="changed">Called with each new value, on any thread.</param>
    /// <returns>A handle that stops watching.</returns>
    IDisposable Watch(StateKey key, Action<ScriptValue> changed);
}
