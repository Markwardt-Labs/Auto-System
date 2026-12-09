namespace Markwardt.ControlScript;

/// <summary>
/// Collects the cleanups registered with <c>OnCleanup</c> during one run of an effect.
/// </summary>
internal interface ICleanupScope
{
    /// <summary>
    /// Registers a cleanup.
    /// </summary>
    /// <param name="cleanup">The cleanup.</param>
    /// <exception cref="ScriptException"><c>ValueError</c> when the scope has already been cleaned up.</exception>
    void AddCleanup(Func<ValueTask> cleanup);
}

/// <summary>
/// The default scope; cleanups run once, in reverse registration order.
/// </summary>
internal sealed class CleanupScope : ICleanupScope
{
    private readonly object gate = new();
    private readonly List<Func<ValueTask>> cleanups = [];
    private bool finished;

    /// <inheritdoc />
    public void AddCleanup(Func<ValueTask> cleanup)
    {
        lock (gate)
        {
            if (finished)
            {
                throw ScriptException.ValueError("OnCleanup was called after the effect run it belongs to was cleaned up");
            }

            cleanups.Add(cleanup);
        }
    }

    /// <summary>
    /// Runs the cleanups. A cleanup that throws does not stop the others.
    /// </summary>
    /// <param name="failed">Called with each error.</param>
    /// <returns>A task completing when every cleanup has run.</returns>
    public async ValueTask Run(Action<Exception> failed)
    {
        List<Func<ValueTask>> pending;
        lock (gate)
        {
            finished = true;
            pending = [.. cleanups];
            cleanups.Clear();
        }

        pending.Reverse();
        foreach (Func<ValueTask> cleanup in pending)
        {
            try
            {
                await cleanup();
            }
            catch (Exception exception)
            {
                failed(exception);
            }
        }
    }
}
