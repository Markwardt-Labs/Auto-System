namespace Markwardt.ControlScript;

/// <summary>
/// A state store whose target is chosen after the program was loaded: the program must be loaded and approved before the instance context that the real store belongs to exists.
/// </summary>
internal interface IForwardingStateStore : IStateStore
{
    /// <summary>
    /// Occurs when the target kept a stored value that could not be restored, with the reason.
    /// </summary>
    event Action<StateKey, string>? Rejected;

    /// <summary>
    /// Gets or sets the store that receives the calls.
    /// </summary>
    IStateStore? Target { get; set; }
}

/// <inheritdoc />
internal sealed class ForwardingStateStore : IForwardingStateStore
{
    /// <inheritdoc />
    public event Action<StateKey, string>? Rejected;

    /// <inheritdoc />
    public IStateStore? Target { get; set; }

    private IStateStore Required => Target ?? throw ScriptException.UnsupportedError("The saved states of the instance are not available before it is approved");

    /// <inheritdoc />
    public ValueTask<ScriptValue?> Load(StateKey key, CancellationToken cancellation = default)
        => Required.Load(key, cancellation);

    /// <inheritdoc />
    public ValueTask Save(StateKey key, ScriptValue value, CancellationToken cancellation = default)
        => Required.Save(key, value, cancellation);

    /// <inheritdoc />
    public async ValueTask Reject(StateKey key, ScriptValue value, string reason, CancellationToken cancellation = default)
    {
        await Required.Reject(key, value, reason, cancellation);
        Rejected?.Invoke(key, reason);
    }

    /// <inheritdoc />
    public IDisposable Watch(StateKey key, Action<ScriptValue> changed)
        => Required.Watch(key, changed);
}
