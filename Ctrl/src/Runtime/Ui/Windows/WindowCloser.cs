namespace Markwardt.ControlScript;

/// <summary>
/// Closes windows on behalf of their handles: runs the <c>Close</c> handlers, which may cancel, then destroys the window.
/// </summary>
internal interface IWindowCloser
{
    /// <summary>
    /// Closes a window.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="result">The result handed to <c>Wait()</c>, or <see langword="null" />.</param>
    /// <param name="force">Whether to skip the <c>Close</c> handlers.</param>
    /// <param name="cancellation">Cancels the wait for the handlers.</param>
    /// <returns>True when the window closed, false when a handler cancelled the close.</returns>
    ValueTask<bool> Close(IWindowInstance window, ScriptValue? result, bool force = false, CancellationToken cancellation = default);
}
