namespace Markwardt.ControlScript;

/// <summary>
/// A platform with no display: windows are bitmaps, input is injected, the clipboard is a string, dialogs are answered by a settable provider and the clock only moves when told to. It is what <c>ctrl test</c>, <c>ctrl input</c>, <c>ctrl screenshot</c> and headless runtimes use.
/// </summary>
internal interface IOffscreenPlatform : IPlatform
{
    /// <summary>
    /// Gets or sets the provider that answers dialogs.
    /// </summary>
    new IPlatformDialogs Dialogs { get; set; }

    /// <summary>
    /// Gets or sets the high-DPI scale new windows get.
    /// </summary>
    double Scale { get; set; }

    /// <summary>
    /// Gets the open offscreen windows.
    /// </summary>
    IReadOnlyList<IOffscreenWindow> OffscreenWindows { get; }

    /// <summary>
    /// Creates a window that can be driven programmatically.
    /// </summary>
    /// <param name="options">The window settings.</param>
    /// <returns>The window.</returns>
    new IOffscreenWindow CreateWindow(PlatformWindowOptions options);

    /// <summary>
    /// Moves the virtual clock forward.
    /// </summary>
    /// <param name="milliseconds">The time to add.</param>
    void Advance(double milliseconds);

    /// <summary>
    /// Simulates the loss of the display, as a compositor that exits causes on a real platform.
    /// </summary>
    void Lose();
}

/// <inheritdoc />
internal sealed class OffscreenPlatform : IOffscreenPlatform
{
    private readonly List<OffscreenWindow> windows = [];

    private uint nextId = 1;

    private double now;

    /// <inheritdoc />
    public string Name => "Offscreen";

    /// <inheritdoc />
    public bool IsHeadless => true;

    /// <inheritdoc />
    public bool IsLost { get; private set; }

    /// <inheritdoc />
    public double NowMilliseconds => now;

    /// <inheritdoc />
    public IPlatformClipboard Clipboard { get; } = new MemoryClipboard();

    /// <inheritdoc />
    public IPlatformDialogs Dialogs { get; set; } = new DecliningDialogs();

    /// <inheritdoc />
    public double Scale { get; set; } = 1;

    /// <inheritdoc />
    public IReadOnlyList<IPlatformWindow> Windows => [.. windows];

    /// <inheritdoc />
    public IReadOnlyList<IOffscreenWindow> OffscreenWindows => [.. windows];

    /// <inheritdoc />
    public IReadOnlyList<DisplayInfo> GetDisplays()
        => [new DisplayInfo { Name = "Offscreen", X = 0, Y = 0, Width = 1920, Height = 1080, Scale = Scale, IsPrimary = true }];

    /// <inheritdoc />
    public void Lose()
    {
        IsLost = true;
    }

    /// <inheritdoc />
    public IOffscreenWindow CreateWindow(PlatformWindowOptions options)
    {
        OffscreenWindow window = new(this, nextId++, options, Scale);
        windows.Add(window);
        return window;
    }

    /// <inheritdoc />
    IPlatformWindow IPlatform.CreateWindow(PlatformWindowOptions options)
        => CreateWindow(options);

    /// <inheritdoc />
    public int PumpEvents(int timeoutMilliseconds = 0)
        => 0;

    /// <inheritdoc />
    public void Wake()
    {
    }

    /// <inheritdoc />
    public void Advance(double milliseconds)
        => now += milliseconds;

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (OffscreenWindow window in windows.ToArray())
        {
            window.Close();
        }
    }

    /// <summary>
    /// Forgets a closed window.
    /// </summary>
    /// <param name="window">The window.</param>
    internal void Remove(OffscreenWindow window)
        => windows.Remove(window);
}
