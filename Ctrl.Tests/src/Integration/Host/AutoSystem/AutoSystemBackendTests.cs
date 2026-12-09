namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Integration")]
public sealed class AutoSystemBackendTests : IAsyncLifetime
{
    private readonly TemporaryFolder folder = new();
    private FakeCompositorSocket socket = null!;
    private CompositorLink link = null!;
    private AutoSystemBackend backend = null!;

    public Task InitializeAsync()
    {
        socket = new FakeCompositorSocket(folder.Combine("auto-system.sock"));
        link = new CompositorLink(new Dictionary<string, string> { ["AUTOSYS_IPC_SOCKET"] = socket.Path });
        backend = new AutoSystemBackend(link, new CompositorKeys());
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await link.DisposeAsync();
        await socket.DisposeAsync();
        folder.Dispose();
    }

    private void Png(string path, int width, int height, SKColor color)
    {
        using SKBitmap bitmap = new(width, height);
        bitmap.Erase(color);
        using SKImage image = SKImage.FromBitmap(bitmap);
        using FileStream stream = File.Create(path);
        image.Encode(SKEncodedImageFormat.Png, 100).SaveTo(stream);
    }

    private JsonObject Window(int id, string role, string title, bool focused = false)
        => new() { ["id"] = id, ["role"] = role, ["title"] = title, ["app_id"] = $"app{id}", ["pid"] = 100 + id, ["x"] = 10, ["y"] = 20, ["width"] = 300, ["height"] = 200, ["focused"] = focused, ["maximized"] = id == 2 };

    [Fact]
    public void ItOffersEveryWindowCapability()
    {
        foreach (string capability in new[] { "ListWindows", "ControlWindows", "SendInput", "CaptureScreen", "GlobalHotkeys" })
        {
            Assert.Contains(capability, backend.Capabilities);
            Assert.Null(backend.Reason(capability));
        }

        Assert.NotNull(backend.Reason("Accessibility"));
    }

    [Fact]
    public async Task OnlyApplicationWindowsAreListedWithTheirDetails()
    {
        socket.Handler = _ => new JsonObject { ["ok"] = true, ["windows"] = new JsonArray(Window(1, "normal", "Editor", focused: true), Window(2, "normal", "Terminal"), Window(3, "control", "auto-system.control")) };

        IReadOnlyList<DesktopWindowInfo> windows = await backend.Windows();

        Assert.Equal(["1", "2"], windows.Select(window => window.Identifier));
        DesktopWindowInfo editor = windows[0];
        Assert.Equal("Editor", editor.Title);
        Assert.Equal("app1", editor.ApplicationName);
        Assert.Equal(101, editor.ProcessId);
        Assert.Equal((10, 20, 300, 200), (editor.X, editor.Y, editor.Width, editor.Height));
        Assert.True(editor.IsFocused);
        Assert.False(editor.IsMaximized);
        Assert.True(windows[1].IsMaximized);
    }

    [Fact]
    public async Task DisplaysComeFromTheOutputs()
    {
        socket.Handler = _ => new JsonObject { ["ok"] = true, ["outputs"] = new JsonArray(new JsonObject { ["name"] = "DP-1", ["x"] = 0, ["y"] = 0, ["width"] = 1920, ["height"] = 1080, ["scale"] = 1.5, ["primary"] = true }) };

        DesktopDisplayInfo display = Assert.Single(await backend.Displays());

        Assert.Equal("DP-1", display.Name);
        Assert.Equal((1920, 1080), (display.Width, display.Height));
        Assert.Equal(1.5, display.Scale);
        Assert.True(display.IsPrimary);
    }

    [Fact]
    public async Task WindowCommandsCarryTheWindowIdentifier()
    {
        await backend.Focus("7");
        await backend.Close("7");
        await backend.Maximize("7");
        await backend.Restore("7");
        await backend.Move("7", 5, 6, 400, 300);

        string[] commands = [.. socket.Commands];
        Assert.Equal(["focus", "close", "maximize", "maximize", "move", "resize"], commands);
        Assert.All(socket.Received, request => Assert.Equal(7, request["window"]!.GetValue<int>()));
        Assert.True(socket.Received[2]["value"]!.GetValue<bool>());
        Assert.False(socket.Received[3]["value"]!.GetValue<bool>());
        Assert.Equal(400, socket.Received[5]["width"]!.GetValue<int>());
    }

    [Fact]
    public async Task AMoveWithoutASizeDoesNotResize()
    {
        await backend.Move("7", 5, 6, null, null);

        Assert.Equal(["move"], socket.Commands);
    }

    [Fact]
    public async Task ANonNumericWindowIdentifierIsAValueError()
        => Assert.Equal("ValueError", (await Assert.ThrowsAsync<ScriptException>(async () => await backend.Focus("0x04200003"))).Error.Kind.Name);

    [Fact]
    public async Task MinimizingIsUnsupportedBecauseTheCompositorHasNone()
        => Assert.Equal("UnsupportedError", (await Assert.ThrowsAsync<ScriptException>(async () => await backend.Minimize("7"))).Error.Kind.Name);

    [Fact]
    public async Task ASendKeyPressesTheModifiersAroundTheKeyAndReleasesThemInReverse()
    {
        await backend.SendKey("S", ["Control", "Shift"]);

        string[] steps = [.. socket.Received.Select(request => $"{request["key"]}:{request["state"]}")];
        Assert.Equal(["ctrl:press", "shift:press", "s:tap", "shift:release", "ctrl:release"], steps);
    }

    [Fact]
    public async Task TheModifiersAreReleasedEvenWhenTheKeyFails()
    {
        socket.Handler = request => request["state"]?.GetValue<string>() == "tap" ? new JsonObject { ["ok"] = false, ["error"] = "unknown key" } : new JsonObject { ["ok"] = true };

        await Assert.ThrowsAsync<ScriptException>(async () => await backend.SendKey("S", ["Control"]));

        Assert.Equal("ctrl:release", $"{socket.Received[^1]["key"]}:{socket.Received[^1]["state"]}");
    }

    [Fact]
    public async Task TypingTextAndPointerActionsUseTheInjectionCommands()
    {
        await backend.TypeText("Hi 5");
        await backend.MovePointer(30, 40);
        await backend.ClickPointer("Right", 2);
        await backend.ScrollPointer(1, -2);

        Assert.Equal(["inject_text", "inject_motion", "inject_button", "inject_button", "inject_axis"], socket.Commands);
        Assert.Equal("Hi 5", socket.Received[0]["text"]!.GetValue<string>());
        Assert.Equal(30, socket.Received[1]["x"]!.GetValue<int>());
        Assert.Equal("right", socket.Received[2]["button"]!.GetValue<string>());
        Assert.Equal(-2, socket.Received[4]["dy"]!.GetValue<int>());
    }

    [Fact]
    public async Task ThePointerPositionIsRounded()
    {
        socket.Handler = _ => new JsonObject { ["ok"] = true, ["x"] = 10.6, ["y"] = 3.2 };

        Assert.Equal(new DesktopPoint(11, 3), await backend.PointerPosition());
    }

    [Fact]
    public async Task ARegisteredHotkeyIsGrabbedWithCompositorNames()
    {
        await using IAsyncDisposable registration = await backend.RegisterHotkey("F5", ["Control", "Alternate"], () => ValueTask.CompletedTask);

        JsonObject grab = socket.Received.Single();
        Assert.Equal("f5", grab["key"]!.GetValue<string>());
        Assert.Equal(["Control", "Alt"], grab["modifiers"]!.AsArray().Select(item => item!.GetValue<string>()));
    }

    [Fact]
    public async Task AScreenshotComposesEveryOutputOnTheDesktop()
    {
        socket.Handler = request =>
        {
            switch (request["cmd"]!.GetValue<string>())
            {
                case "list_outputs":
                    return new JsonObject { ["ok"] = true, ["outputs"] = new JsonArray(new JsonObject { ["name"] = "A", ["x"] = 0, ["y"] = 0, ["width"] = 4, ["height"] = 4 }, new JsonObject { ["name"] = "B", ["x"] = 4, ["y"] = 0, ["width"] = 4, ["height"] = 4 }) };
                case "screenshot":
                    Png(request["path"]!.GetValue<string>(), 4, 4, request["output"]!.GetValue<string>() == "A" ? SKColors.Red : SKColors.Blue);
                    return new JsonObject { ["ok"] = true };
                default:
                    return new JsonObject { ["ok"] = true };
            }
        };

        string path = await backend.Screenshot(new DesktopCaptureRequest());

        using SKBitmap shot = SKBitmap.Decode(path);
        File.Delete(path);
        Assert.Equal((8, 4), (shot.Width, shot.Height));
        Assert.Equal(SKColors.Red, shot.GetPixel(1, 1));
        Assert.Equal(SKColors.Blue, shot.GetPixel(6, 1));
    }

    [Fact]
    public async Task AScreenshotOfARegionCropsIt()
    {
        socket.Handler = request => request["cmd"]!.GetValue<string>() switch
        {
            "list_outputs" => new JsonObject { ["ok"] = true, ["outputs"] = new JsonArray(new JsonObject { ["name"] = "A", ["x"] = 0, ["y"] = 0, ["width"] = 10, ["height"] = 10 }) },
            "screenshot" => ShotOf(request),
            _ => new JsonObject { ["ok"] = true },
        };

        string path = await backend.Screenshot(new DesktopCaptureRequest { X = 2, Y = 3, Width = 4, Height = 5 });

        using SKBitmap shot = SKBitmap.Decode(path);
        File.Delete(path);
        Assert.Equal((4, 5), (shot.Width, shot.Height));
    }

    [Fact]
    public async Task AScreenshotOfAWindowUsesItsGeometry()
    {
        socket.Handler = request => request["cmd"]!.GetValue<string>() switch
        {
            "list_outputs" => new JsonObject { ["ok"] = true, ["outputs"] = new JsonArray(new JsonObject { ["name"] = "A", ["x"] = 0, ["y"] = 0, ["width"] = 500, ["height"] = 400 }) },
            "list_windows" => new JsonObject { ["ok"] = true, ["windows"] = new JsonArray(Window(1, "normal", "Editor")) },
            "screenshot" => ShotOf(request, 500, 400),
            _ => new JsonObject { ["ok"] = true },
        };

        string path = await backend.Screenshot(new DesktopCaptureRequest { Window = "1" });

        using SKBitmap shot = SKBitmap.Decode(path);
        File.Delete(path);
        Assert.Equal((300, 200), (shot.Width, shot.Height));
    }

    [Fact]
    public async Task AScreenshotOfAnUnknownWindowIsNotFound()
    {
        socket.Handler = request => request["cmd"]!.GetValue<string>() switch
        {
            "list_outputs" => new JsonObject { ["ok"] = true, ["outputs"] = new JsonArray(new JsonObject { ["name"] = "A", ["x"] = 0, ["y"] = 0, ["width"] = 5, ["height"] = 5 }) },
            "list_windows" => new JsonObject { ["ok"] = true, ["windows"] = new JsonArray() },
            _ => new JsonObject { ["ok"] = true },
        };

        Assert.Equal("NotFoundError", (await Assert.ThrowsAsync<ScriptException>(async () => await backend.Screenshot(new DesktopCaptureRequest { Window = "9" }))).Error.Kind.Name);
    }

    private JsonObject ShotOf(JsonObject request, int width = 10, int height = 10)
    {
        Png(request["path"]!.GetValue<string>(), width, height, SKColors.Green);
        return new JsonObject { ["ok"] = true };
    }
}
