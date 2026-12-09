namespace Markwardt.ControlScript;

/// <summary>
/// What a desktop session lets the runtime do to other applications. A backend reports the capabilities it has, and the library throws <c>UnsupportedError</c> for the others.
/// </summary>
internal interface IDesktopBackend
{
    /// <summary>
    /// Gets the backend name, for diagnostics.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the <c>DesktopCapability</c> member names this backend provides among <c>ListWindows</c>, <c>ControlWindows</c>, <c>SendInput</c>, <c>CaptureScreen</c> and <c>GlobalHotkeys</c>.
    /// </summary>
    IReadOnlySet<string> Capabilities { get; }

    /// <summary>
    /// Explains why a capability is missing.
    /// </summary>
    /// <param name="capability">The capability member name.</param>
    /// <returns>The reason, or <see langword="null" /> when the capability is present.</returns>
    string? Reason(string capability);

    /// <summary>
    /// Lists the displays.
    /// </summary>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The displays, empty when they cannot be read.</returns>
    ValueTask<IReadOnlyList<DesktopDisplayInfo>> Displays(CancellationToken cancellation = default);

    /// <summary>
    /// Lists the windows of other applications.
    /// </summary>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The windows.</returns>
    ValueTask<IReadOnlyList<DesktopWindowInfo>> Windows(CancellationToken cancellation = default);

    /// <summary>
    /// Raises and focuses a window, restoring it when minimized.
    /// </summary>
    /// <param name="window">The window identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the request was sent.</returns>
    ValueTask Focus(string window, CancellationToken cancellation = default);

    /// <summary>
    /// Asks a window to close.
    /// </summary>
    /// <param name="window">The window identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the request was sent.</returns>
    ValueTask Close(string window, CancellationToken cancellation = default);

    /// <summary>
    /// Minimizes a window.
    /// </summary>
    /// <param name="window">The window identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the request was sent.</returns>
    ValueTask Minimize(string window, CancellationToken cancellation = default);

    /// <summary>
    /// Maximizes a window.
    /// </summary>
    /// <param name="window">The window identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the request was sent.</returns>
    ValueTask Maximize(string window, CancellationToken cancellation = default);

    /// <summary>
    /// Restores a minimized or maximized window.
    /// </summary>
    /// <param name="window">The window identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the request was sent.</returns>
    ValueTask Restore(string window, CancellationToken cancellation = default);

    /// <summary>
    /// Moves and optionally resizes a window.
    /// </summary>
    /// <param name="window">The window identifier.</param>
    /// <param name="x">The new x.</param>
    /// <param name="y">The new y.</param>
    /// <param name="width">The new width, or <see langword="null" /> to keep it.</param>
    /// <param name="height">The new height, or <see langword="null" /> to keep it.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the request was sent.</returns>
    ValueTask Move(string window, int x, int y, int? width, int? height, CancellationToken cancellation = default);

    /// <summary>
    /// Presses and releases a key with modifiers.
    /// </summary>
    /// <param name="key">The <c>Key</c> member name.</param>
    /// <param name="modifiers">The <c>ModifierKey</c> member names.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the key was sent.</returns>
    ValueTask SendKey(string key, IReadOnlyList<string> modifiers, CancellationToken cancellation = default);

    /// <summary>
    /// Types text into the focused application.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the text was typed.</returns>
    ValueTask TypeText(string text, CancellationToken cancellation = default);

    /// <summary>
    /// Moves the pointer.
    /// </summary>
    /// <param name="x">The x in desktop space.</param>
    /// <param name="y">The y in desktop space.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the pointer moved.</returns>
    ValueTask MovePointer(int x, int y, CancellationToken cancellation = default);

    /// <summary>
    /// Clicks a pointer button at the current position.
    /// </summary>
    /// <param name="button">The <c>MouseButton</c> member name.</param>
    /// <param name="count">How many clicks.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the clicks were sent.</returns>
    ValueTask ClickPointer(string button, int count, CancellationToken cancellation = default);

    /// <summary>
    /// Scrolls at the current pointer position.
    /// </summary>
    /// <param name="deltaX">Notches to the right, negative to the left.</param>
    /// <param name="deltaY">Notches down, negative up.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the scroll events were sent.</returns>
    ValueTask ScrollPointer(int deltaX, int deltaY, CancellationToken cancellation = default);

    /// <summary>
    /// Reads the pointer position.
    /// </summary>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The position.</returns>
    ValueTask<DesktopPoint> PointerPosition(CancellationToken cancellation = default);

    /// <summary>
    /// Captures a PNG into a new temporary file.
    /// </summary>
    /// <param name="request">What to capture.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The path of the temporary PNG, which the caller moves or deletes.</returns>
    ValueTask<string> Screenshot(DesktopCaptureRequest request, CancellationToken cancellation = default);

    /// <summary>
    /// Registers a global hotkey.
    /// </summary>
    /// <param name="key">The <c>Key</c> member name.</param>
    /// <param name="modifiers">The <c>ModifierKey</c> member names.</param>
    /// <param name="pressed">Called on a background thread each time the combination is pressed.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The registration; disposing it unregisters the hotkey.</returns>
    ValueTask<IAsyncDisposable> RegisterHotkey(string key, IReadOnlyList<string> modifiers, Func<ValueTask> pressed, CancellationToken cancellation = default);
}
