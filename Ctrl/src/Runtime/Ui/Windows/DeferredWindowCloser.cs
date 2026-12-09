namespace Markwardt.ControlScript;

/// <summary>
/// A closer whose target is set after construction, which lets the window manager and the observers it creates refer to each other.
/// </summary>
internal sealed class DeferredWindowCloser : IWindowCloser
{
    /// <summary>
    /// Gets or sets the closer that does the work.
    /// </summary>
    public IWindowCloser? Target { get; set; }

    /// <inheritdoc />
    public ValueTask<bool> Close(IWindowInstance window, ScriptValue? result, bool force = false, CancellationToken cancellation = default)
        => (Target ?? throw new InvalidOperationException("The window closer is not set up")).Close(window, result, force, cancellation);
}
