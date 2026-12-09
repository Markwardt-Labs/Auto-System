namespace Markwardt.ControlScript;

/// <summary>
/// Runs an action once when disposed.
/// </summary>
/// <param name="action">The action to run.</param>
internal sealed class ActionDisposable(Action action) : IDisposable
{
    private Action? pending = action;

    /// <inheritdoc />
    public void Dispose()
        => Interlocked.Exchange(ref pending, null)?.Invoke();
}
