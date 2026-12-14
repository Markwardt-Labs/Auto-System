namespace Markwardt.ControlScript;

/// <summary>
/// The windowing system seam: creates windows, delivers their events, and provides clipboard, dialogs, displays and a monotonic clock. Everything above it is independent of SDL.
/// </summary>
internal interface IPlatform : IDisposable
{
    /// <summary>
    /// Gets a short description of the implementation, for diagnostics.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets a value indicating whether the platform has no real display.
    /// </summary>
    bool IsHeadless { get; }

    /// <summary>
    /// Gets a value indicating whether the connection to the display is gone for good, after which no window can be shown and no event arrives.
    /// </summary>
    bool IsLost { get; }

    /// <summary>
    /// Gets the monotonic clock in milliseconds.
    /// </summary>
    double NowMilliseconds { get; }

    /// <summary>
    /// Gets the text clipboard.
    /// </summary>
    IPlatformClipboard Clipboard { get; }

    /// <summary>
    /// Gets the native dialogs.
    /// </summary>
    IPlatformDialogs Dialogs { get; }

    /// <summary>
    /// Gets the open windows.
    /// </summary>
    IReadOnlyList<IPlatformWindow> Windows { get; }

    /// <summary>
    /// Lists the displays.
    /// </summary>
    /// <returns>The displays, the primary one first.</returns>
    IReadOnlyList<DisplayInfo> GetDisplays();

    /// <summary>
    /// Creates and shows a window.
    /// </summary>
    /// <param name="options">The window settings.</param>
    /// <returns>The window.</returns>
    IPlatformWindow CreateWindow(PlatformWindowOptions options);

    /// <summary>
    /// Collects the pending events and raises them on their windows.
    /// </summary>
    /// <param name="timeoutMilliseconds">How long to wait for an event when none is pending, or zero to return at once.</param>
    /// <returns>The number of events raised.</returns>
    int PumpEvents(int timeoutMilliseconds = 0);

    /// <summary>
    /// Makes a waiting <see cref="PumpEvents" /> return. May be called from any thread.
    /// </summary>
    void Wake();
}
