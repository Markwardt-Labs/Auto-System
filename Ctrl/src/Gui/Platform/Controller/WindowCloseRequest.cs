namespace Markwardt.ControlScript;

/// <summary>
/// A request to close a window that the observer can cancel, or postpone while a handler that suspends finishes.
/// </summary>
internal sealed class WindowCloseRequest
{
    /// <summary>
    /// Gets a value indicating whether the observer cancelled the close.
    /// </summary>
    public bool IsCancelled { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the observer took over the decision: the window stays open until it calls <see cref="IWindowController.Close" />.
    /// </summary>
    public bool IsDeferred { get; private set; }

    /// <summary>
    /// Keeps the window open.
    /// </summary>
    public void Cancel()
        => IsCancelled = true;

    /// <summary>
    /// Keeps the window open for now and leaves closing it to the observer.
    /// </summary>
    public void Defer()
        => IsDeferred = true;
}
