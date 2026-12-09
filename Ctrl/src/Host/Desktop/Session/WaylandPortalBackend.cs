namespace Markwardt.ControlScript;

/// <summary>
/// The backend of a Wayland session. Wayland deliberately keeps applications from listing windows, injecting input and grabbing keys, and no foreign-toplevel or remote-desktop path is implemented, so only screenshots through the screenshot portal are offered.
/// </summary>
/// <param name="transport">Talks to the portal.</param>
/// <param name="hasScreenshotPortal">Whether the portal service offers the screenshot interface.</param>
internal sealed class WaylandPortalBackend(IDbusTransport transport, bool hasScreenshotPortal) : IDesktopBackend
{
    private readonly UnsupportedDesktopBackend unsupported = new("Wayland", new Dictionary<string, string>
    {
        ["ListWindows"] = "Wayland does not let applications list other windows, and no foreign-toplevel path is implemented",
        ["ControlWindows"] = "Wayland does not let applications control other windows, and no foreign-toplevel path is implemented",
        ["SendInput"] = "Wayland does not let applications inject input, and the remote-desktop portal is not implemented",
        ["CaptureScreen"] = "the screenshot portal (org.freedesktop.portal.Screenshot) is not available",
        ["GlobalHotkeys"] = "Wayland does not let applications grab keys, and the global-shortcuts portal is not implemented",
    });

    private readonly TimeSpan wait = TimeSpan.FromMinutes(2);

    /// <inheritdoc />
    public string Name => "Wayland portals";

    /// <inheritdoc />
    public IReadOnlySet<string> Capabilities { get; } = hasScreenshotPortal ? new HashSet<string>(["CaptureScreen"], StringComparer.Ordinal) : new HashSet<string>(StringComparer.Ordinal);

    private string PictureUri(DbusValue results)
    {
        foreach (DbusValue entry in results.Items)
        {
            if (entry.Items[0].Scalar is "uri" && entry.Items[1].Items[0].Scalar is string uri)
            {
                return uri;
            }
        }

        throw ScriptException.ProcessError("The screenshot portal returned no picture");
    }

    private string Crop(string source, DesktopCaptureRequest request)
    {
        using SKBitmap bitmap = SKBitmap.Decode(source) ?? throw ScriptException.ProcessError("The screenshot portal returned an unreadable picture");
        int x = Math.Clamp(request.X ?? 0, 0, bitmap.Width);
        int y = Math.Clamp(request.Y ?? 0, 0, bitmap.Height);
        int width = Math.Clamp(request.Width ?? bitmap.Width - x, 0, bitmap.Width - x);
        int height = Math.Clamp(request.Height ?? bitmap.Height - y, 0, bitmap.Height - y);
        if (width == 0 || height == 0)
        {
            throw ScriptException.ValueError("The screenshot region is empty");
        }

        using SKBitmap region = new(width, height);
        if (!bitmap.ExtractSubset(region, new SKRectI(x, y, x + width, y + height)))
        {
            throw ScriptException.ProcessError("Cannot crop the screenshot");
        }

        string output = Path.Combine(Path.GetTempPath(), $"ctrl-shot-{Guid.NewGuid():N}.png");
        using SKImage image = SKImage.FromBitmap(region);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream stream = File.Create(output);
        data.SaveTo(stream);
        return output;
    }

    /// <inheritdoc />
    public string? Reason(string capability)
        => Capabilities.Contains(capability) ? null : unsupported.Reason(capability);

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<DesktopDisplayInfo>> Displays(CancellationToken cancellation = default)
        => unsupported.Displays(cancellation);

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<DesktopWindowInfo>> Windows(CancellationToken cancellation = default)
        => unsupported.Windows(cancellation);

    /// <inheritdoc />
    public ValueTask Focus(string window, CancellationToken cancellation = default)
        => unsupported.Focus(window, cancellation);

    /// <inheritdoc />
    public ValueTask Close(string window, CancellationToken cancellation = default)
        => unsupported.Close(window, cancellation);

    /// <inheritdoc />
    public ValueTask Minimize(string window, CancellationToken cancellation = default)
        => unsupported.Minimize(window, cancellation);

    /// <inheritdoc />
    public ValueTask Maximize(string window, CancellationToken cancellation = default)
        => unsupported.Maximize(window, cancellation);

    /// <inheritdoc />
    public ValueTask Restore(string window, CancellationToken cancellation = default)
        => unsupported.Restore(window, cancellation);

    /// <inheritdoc />
    public ValueTask Move(string window, int x, int y, int? width, int? height, CancellationToken cancellation = default)
        => unsupported.Move(window, x, y, width, height, cancellation);

    /// <inheritdoc />
    public ValueTask SendKey(string key, IReadOnlyList<string> modifiers, CancellationToken cancellation = default)
        => unsupported.SendKey(key, modifiers, cancellation);

    /// <inheritdoc />
    public ValueTask TypeText(string text, CancellationToken cancellation = default)
        => unsupported.TypeText(text, cancellation);

    /// <inheritdoc />
    public ValueTask MovePointer(int x, int y, CancellationToken cancellation = default)
        => unsupported.MovePointer(x, y, cancellation);

    /// <inheritdoc />
    public ValueTask ClickPointer(string button, int count, CancellationToken cancellation = default)
        => unsupported.ClickPointer(button, count, cancellation);

    /// <inheritdoc />
    public ValueTask ScrollPointer(int deltaX, int deltaY, CancellationToken cancellation = default)
        => unsupported.ScrollPointer(deltaX, deltaY, cancellation);

    /// <inheritdoc />
    public ValueTask<DesktopPoint> PointerPosition(CancellationToken cancellation = default)
        => unsupported.PointerPosition(cancellation);

    /// <inheritdoc />
    public ValueTask<IAsyncDisposable> RegisterHotkey(string key, IReadOnlyList<string> modifiers, Func<ValueTask> pressed, CancellationToken cancellation = default)
        => unsupported.RegisterHotkey(key, modifiers, pressed, cancellation);

    /// <inheritdoc />
    public async ValueTask<string> Screenshot(DesktopCaptureRequest request, CancellationToken cancellation = default)
    {
        if (!hasScreenshotPortal)
        {
            return await unsupported.Screenshot(request, cancellation);
        }

        if (request.Window is not null)
        {
            throw ScriptException.UnsupportedError("The CaptureScreen capability on Wayland captures the whole desktop only, not one window", MapValue.Of([new("Capability", "CaptureScreen")]));
        }

        string token = "ctrl" + Guid.NewGuid().ToString("N");
        await using IDbusSubscription responses = await transport.Subscribe("Session", new DbusMatch { Interface = "org.freedesktop.portal.Request", Member = "Response" }, cancellation);
        IReadOnlyList<DbusValue> handle = await transport.Call("Session", new DbusCall
        {
            Destination = "org.freedesktop.portal.Desktop",
            Path = "/org/freedesktop/portal/desktop",
            Interface = "org.freedesktop.portal.Screenshot",
            Member = "Screenshot",
            Arguments = [DbusValue.String(string.Empty), DbusValue.Dictionary([new("handle_token", DbusValue.String(token)), new("interactive", DbusValue.Boolean(false))])],
        }, cancellation);
        string requestPath = handle.Count > 0 ? (string?)handle[0].Scalar ?? string.Empty : string.Empty;
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(wait);
        while (await responses.Next(timeout.Token) is { } message)
        {
            if (message.Path != requestPath || message.Body.Count < 2)
            {
                continue;
            }

            if ((uint)message.Body[0].Scalar! != 0)
            {
                throw ScriptException.PermissionError("The screenshot was refused or cancelled in the desktop's screenshot dialog");
            }

            string uri = PictureUri(message.Body[1]);
            string path = new Uri(uri).LocalPath;
            try
            {
                return request.HasRegion ? Crop(path, request) : CopyOut(path);
            }
            finally
            {
                File.Delete(path);
            }
        }

        throw ScriptException.TimeoutError("The screenshot portal did not answer");
    }

    private string CopyOut(string path)
    {
        string output = Path.Combine(Path.GetTempPath(), $"ctrl-shot-{Guid.NewGuid():N}.png");
        File.Copy(path, output);
        return output;
    }
}
