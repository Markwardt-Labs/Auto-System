namespace Markwardt.ControlScript;

/// <summary>
/// Supplies the window hosts of the runtime: one that shows windows on the display and one that renders only offscreen. Each is created and started the first time it is needed.
/// </summary>
internal interface IWindowHostProvider : IAsyncDisposable
{
    /// <summary>
    /// Gets the GUI foundation services every host shares.
    /// </summary>
    GuiServices Services { get; }

    /// <summary>
    /// Gets a started window host.
    /// </summary>
    /// <param name="headless">Whether the host renders only offscreen.</param>
    /// <returns>The host.</returns>
    IWindowHost Get(bool headless);
}

/// <summary>
/// The default provider: SDL windows for the display and the offscreen platform for headless instances.
/// </summary>
internal sealed class WindowHostProvider : IWindowHostProvider
{
    private readonly Lock gate = new();
    private IWindowHost? display;
    private IWindowHost? offscreen;
    private OffscreenPlatform? offscreenPlatform;

    /// <inheritdoc />
    public GuiServices Services { get; } = new();

    /// <inheritdoc />
    public IWindowHost Get(bool headless)
    {
        lock (gate)
        {
            if (headless)
            {
                if (offscreen is null)
                {
                    offscreenPlatform = new OffscreenPlatform();
                    offscreen = new WindowHost(offscreenPlatform, new IWindowController.Factory(Services));
                    offscreen.Start();
                }

                return offscreen;
            }

            if (display is null)
            {
                display = new WindowHost(() => new SdlPlatform(), new IWindowController.Factory(Services));
                display.Start();
            }

            return display;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        IWindowHost?[] hosts;
        lock (gate)
        {
            hosts = [display, offscreen];
            display = null;
            offscreen = null;
        }

        foreach (IWindowHost? host in hosts)
        {
            if (host is not null)
            {
                await host.Stop();
            }
        }

        offscreenPlatform?.Dispose();
    }
}
