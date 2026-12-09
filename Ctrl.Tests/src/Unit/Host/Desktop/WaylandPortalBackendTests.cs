namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class WaylandPortalBackendTests : IDisposable
{
    private readonly FakeDbusTransport transport = new();
    private readonly List<string> files = [];

    public void Dispose()
    {
        foreach (string file in files)
        {
            File.Delete(file);
        }
    }

    private string Picture(int width = 40, int height = 30)
    {
        string path = Path.Combine(Path.GetTempPath(), $"ctrl-portal-{Guid.NewGuid():N}.png");
        using SKBitmap bitmap = new(width, height);
        bitmap.Erase(SKColors.Red);
        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        files.Add(path);
        return path;
    }

    private DbusMessage Response(string path, uint code, string? uri)
        => new()
        {
            Kind = DbusMessageKind.Signal,
            Path = path,
            Interface = "org.freedesktop.portal.Request",
            Member = "Response",
            Body = [DbusValue.UInt32(code), DbusValue.Dictionary(uri is null ? [] : [new("uri", DbusValue.String(uri))])],
        };

    private void Portal(string handle)
        => transport.Handler = (_, _) => [DbusValue.ObjectPath(handle)];

    [Fact]
    public void ItOffersOnlyScreenshotsAndOnlyWithThePortal()
    {
        Assert.Equal(["CaptureScreen"], new WaylandPortalBackend(transport, true).Capabilities);
        Assert.Empty(new WaylandPortalBackend(transport, false).Capabilities);
    }

    [Theory]
    [InlineData("ListWindows", "foreign-toplevel")]
    [InlineData("ControlWindows", "foreign-toplevel")]
    [InlineData("SendInput", "remote-desktop")]
    [InlineData("GlobalHotkeys", "global-shortcuts")]
    public void MissingCapabilitiesExplainTheWaylandLimit(string capability, string hint)
    {
        WaylandPortalBackend backend = new(transport, true);
        Assert.Contains(hint, backend.Reason(capability));
    }

    [Fact]
    public void ScreenshotReasonsAppearOnlyWithoutThePortal()
    {
        Assert.Null(new WaylandPortalBackend(transport, true).Reason("CaptureScreen"));
        Assert.Contains("org.freedesktop.portal.Screenshot", new WaylandPortalBackend(transport, false).Reason("CaptureScreen"));
    }

    [Fact]
    public async Task EverythingElseIsUnsupported()
    {
        WaylandPortalBackend backend = new(transport, true);
        Assert.Empty(await backend.Displays());
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.Windows());
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.Focus("1"));
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.Close("1"));
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.Minimize("1"));
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.Maximize("1"));
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.Restore("1"));
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.Move("1", 0, 0, null, null));
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.SendKey("A", []));
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.TypeText("x"));
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.MovePointer(0, 0));
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.ClickPointer("Left", 1));
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.ScrollPointer(0, 1));
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.PointerPosition());
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.RegisterHotkey("A", ["Control"], () => ValueTask.CompletedTask));
        Assert.Empty(transport.Calls);
    }

    [Fact]
    public async Task ScreenshotWithoutThePortalIsUnsupported()
    {
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await new WaylandPortalBackend(transport, false).Screenshot(new DesktopCaptureRequest()));
        Assert.Contains("CaptureScreen", error.Message);
    }

    [Fact]
    public async Task AWindowScreenshotIsUnsupported()
    {
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await new WaylandPortalBackend(transport, true).Screenshot(new DesktopCaptureRequest { Window = "1" }));
        Assert.Equal("UnsupportedError", error.Error.Kind.Name);
        Assert.Empty(transport.Calls);
    }

    [Fact]
    public async Task ScreenshotAsksThePortalAndCopiesThePicture()
    {
        string picture = Picture();
        Portal("/org/freedesktop/portal/desktop/request/1");
        transport.Subscription.Messages.Writer.TryWrite(Response("/org/freedesktop/portal/desktop/request/1", 0, new Uri(picture).AbsoluteUri));
        string result = await new WaylandPortalBackend(transport, true).Screenshot(new DesktopCaptureRequest());
        files.Add(result);
        DbusCall call = transport.Last;
        Assert.Equal("org.freedesktop.portal.Desktop", call.Destination);
        Assert.Equal("/org/freedesktop/portal/desktop", call.Path);
        Assert.Equal("org.freedesktop.portal.Screenshot", call.Interface);
        Assert.Equal("Screenshot", call.Member);
        Assert.Equal("sa{sv}", string.Concat(call.Arguments.Select(argument => argument.Signature)));
        using SKBitmap bitmap = SKBitmap.Decode(result);
        Assert.Equal((40, 30), (bitmap.Width, bitmap.Height));
        Assert.False(File.Exists(picture));
    }

    [Fact]
    public async Task ScreenshotSubscribesToResponsesBeforeCalling()
    {
        string picture = Picture();
        Portal("/r/1");
        transport.Subscription.Messages.Writer.TryWrite(Response("/r/1", 0, new Uri(picture).AbsoluteUri));
        files.Add(await new WaylandPortalBackend(transport, true).Screenshot(new DesktopCaptureRequest()));
        DbusMatch match = transport.Subscriptions.Single().Match;
        Assert.Equal("org.freedesktop.portal.Request", match.Interface);
        Assert.Equal("Response", match.Member);
        Assert.True(transport.Subscription.Disposed);
    }

    [Fact]
    public async Task ResponsesForOtherRequestsAreIgnored()
    {
        string picture = Picture();
        Portal("/r/mine");
        transport.Subscription.Messages.Writer.TryWrite(Response("/r/other", 0, "file:///nonexistent.png"));
        transport.Subscription.Messages.Writer.TryWrite(Response("/r/mine", 0, new Uri(picture).AbsoluteUri));
        files.Add(await new WaylandPortalBackend(transport, true).Screenshot(new DesktopCaptureRequest()));
    }

    [Fact]
    public async Task ARegionIsCroppedFromThePicture()
    {
        string picture = Picture(100, 80);
        Portal("/r/1");
        transport.Subscription.Messages.Writer.TryWrite(Response("/r/1", 0, new Uri(picture).AbsoluteUri));
        string result = await new WaylandPortalBackend(transport, true).Screenshot(new DesktopCaptureRequest { X = 10, Y = 20, Width = 30, Height = 25 });
        files.Add(result);
        using SKBitmap bitmap = SKBitmap.Decode(result);
        Assert.Equal((30, 25), (bitmap.Width, bitmap.Height));
    }

    [Fact]
    public async Task ARegionBeyondThePictureIsClamped()
    {
        string picture = Picture(100, 80);
        Portal("/r/1");
        transport.Subscription.Messages.Writer.TryWrite(Response("/r/1", 0, new Uri(picture).AbsoluteUri));
        string result = await new WaylandPortalBackend(transport, true).Screenshot(new DesktopCaptureRequest { X = 90, Y = 70, Width = 50, Height = 50 });
        files.Add(result);
        using SKBitmap bitmap = SKBitmap.Decode(result);
        Assert.Equal((10, 10), (bitmap.Width, bitmap.Height));
    }

    [Fact]
    public async Task AnEmptyRegionIsAValueError()
    {
        string picture = Picture(100, 80);
        Portal("/r/1");
        transport.Subscription.Messages.Writer.TryWrite(Response("/r/1", 0, new Uri(picture).AbsoluteUri));
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await new WaylandPortalBackend(transport, true).Screenshot(new DesktopCaptureRequest { X = 500, Width = 10, Height = 10 }));
        Assert.Equal("ValueError", error.Error.Kind.Name);
    }

    [Theory]
    [InlineData(1u)]
    [InlineData(2u)]
    public async Task ACancelledDialogIsAPermissionError(uint code)
    {
        Portal("/r/1");
        transport.Subscription.Messages.Writer.TryWrite(Response("/r/1", code, null));
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await new WaylandPortalBackend(transport, true).Screenshot(new DesktopCaptureRequest()));
        Assert.Equal("PermissionError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task AResponseWithoutAPictureIsAProcessError()
    {
        Portal("/r/1");
        transport.Subscription.Messages.Writer.TryWrite(Response("/r/1", 0, null));
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await new WaylandPortalBackend(transport, true).Screenshot(new DesktopCaptureRequest()));
        Assert.Equal("ProcessError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task AnUnreadablePictureIsAProcessError()
    {
        string bogus = Path.Combine(Path.GetTempPath(), $"ctrl-portal-{Guid.NewGuid():N}.png");
        File.WriteAllText(bogus, "not a png");
        files.Add(bogus);
        Portal("/r/1");
        transport.Subscription.Messages.Writer.TryWrite(Response("/r/1", 0, new Uri(bogus).AbsoluteUri));
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await new WaylandPortalBackend(transport, true).Screenshot(new DesktopCaptureRequest { X = 1, Width = 1, Height = 1 }));
        Assert.Equal("ProcessError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task CancellingStopsWaitingForTheResponse()
    {
        Portal("/r/1");
        using CancellationTokenSource cancel = new(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await new WaylandPortalBackend(transport, true).Screenshot(new DesktopCaptureRequest(), cancel.Token));
    }
}
