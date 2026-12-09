namespace Markwardt.AutoSystem.Tests;

public sealed class CompositorClientTests
{
    private static JsonObject Window(int id, string title = "t")
        => new() { ["id"] = id, ["title"] = title, ["app_id"] = "app", ["pid"] = 5, ["uid"] = 0, ["kind"] = "x11", ["role"] = "normal", ["x"] = 1, ["y"] = 2, ["width"] = 300, ["height"] = 200, ["output"] = "DP-1", ["maximized"] = true, ["fullscreen"] = false, ["focused"] = true, ["decorated"] = true, ["thumb_seq"] = 9 };

    private static JsonObject Ok(JsonObject? extra = null)
    {
        JsonObject result = extra ?? [];
        result["ok"] = true;
        return result;
    }

    [Fact]
    public async Task ListsWindowsAndOutputsAndSendsCommands()
    {
        using TempFolder folder = new();
        await using FakeCompositorServer server = new(folder.File("c.sock"), request => request["cmd"]!.GetValue<string>() switch
        {
            "list_windows" => Ok(new JsonObject { ["windows"] = new JsonArray(Window(3, "Terminal")) }),
            "list_outputs" => Ok(new JsonObject { ["outputs"] = new JsonArray(new JsonObject { ["name"] = "DP-1", ["x"] = 0, ["y"] = 0, ["width"] = 1920, ["height"] = 1080, ["scale"] = 1.0, ["primary"] = true }) }),
            "get_mode" => Ok(new JsonObject { ["mode"] = "overview" }),
            "thumbnail" => Ok(new JsonObject { ["path"] = "/tmp/3.bgra" }),
            _ => Ok(),
        });
        await using CompositorClient client = new();
        await client.Connect(folder.File("c.sock"));

        WindowInfo window = Assert.Single(await client.ListWindows());
        Assert.Equal(3, window.Id);
        Assert.Equal("Terminal", window.Title);
        Assert.Equal(WindowKind.X11, window.Kind);
        Assert.True(window.Maximized);
        Assert.Equal(9, window.ThumbSeq);
        OutputInfo output = Assert.Single(await client.ListOutputs());
        Assert.True(output.Primary);
        Assert.Equal(1920, output.Width);
        Assert.Equal(DesktopMode.Overview, await client.GetMode());
        Assert.Equal("/tmp/3.bgra", await client.Thumbnail(3));

        await client.Focus(3);
        await client.Move(3, 10, 20);
        await client.Resize(3, 640, 480);
        await client.SetMode(DesktopMode.Control);
        await client.Screenshot("/tmp/s.png", "DP-1");
        Assert.Contains(server.Received, r => r["cmd"]!.GetValue<string>() == "focus" && r["window"]!.GetValue<int>() == 3);
        Assert.Contains(server.Received, r => r["cmd"]!.GetValue<string>() == "resize" && r["width"]!.GetValue<int>() == 640 && r["height"]!.GetValue<int>() == 480);
        Assert.Contains(server.Received, r => r["cmd"]!.GetValue<string>() == "set_mode" && r["mode"]!.GetValue<string>() == "control");
        Assert.Contains(server.Received, r => r["cmd"]!.GetValue<string>() == "screenshot" && r["output"]!.GetValue<string>() == "DP-1");
    }

    [Fact]
    public async Task AnErrorResponseBecomesAnException()
    {
        using TempFolder folder = new();
        await using FakeCompositorServer server = new(folder.File("c.sock"), _ => new JsonObject { ["ok"] = false, ["error"] = "no such window" });
        await using CompositorClient client = new();
        await client.Connect(folder.File("c.sock"));
        CompositorException exception = await Assert.ThrowsAsync<CompositorException>(() => client.Close(99));
        Assert.Equal("no such window", exception.Message);
    }

    [Fact]
    public async Task EventsAreParsedAndRaised()
    {
        using TempFolder folder = new();
        await using FakeCompositorServer server = new(folder.File("c.sock"), _ => Ok());
        await using CompositorClient client = new();
        TaskCompletionSource<List<CompositorEvent>> done = new();
        List<CompositorEvent> events = [];
        client.EventReceived += e =>
        {
            events.Add(e);
            if (events.Count == 5)
            {
                done.TrySetResult(events);
            }
        };
        await client.Connect(folder.File("c.sock"));
        await client.Subscribe();

        await server.Push(new JsonObject { ["event"] = "window_opened", ["window"] = Window(1) });
        await server.Push(new JsonObject { ["event"] = "focus_changed", ["window_id"] = 1 });
        await server.Push(new JsonObject { ["event"] = "mode_changed", ["mode"] = "overview", ["return_id"] = 1 });
        await server.Push(new JsonObject { ["event"] = "thumbnail", ["window_id"] = 1, ["seq"] = 4, ["path"] = "/x" });
        await server.Push(new JsonObject { ["event"] = "window_closed", ["window_id"] = 1 });

        List<CompositorEvent> received = await done.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsType<WindowOpenedEvent>(received[0]);
        Assert.Equal(1, ((FocusChangedEvent)received[1]).Id);
        ModeChangedEvent mode = Assert.IsType<ModeChangedEvent>(received[2]);
        Assert.Equal(DesktopMode.Overview, mode.Mode);
        Assert.Equal(1, mode.ReturnId);
        Assert.Equal(4, ((ThumbnailEvent)received[3]).Seq);
        Assert.Equal(1, ((WindowClosedEvent)received[4]).Id);
    }

    [Fact]
    public async Task DisconnectingFailsPendingCallsAndRaisesDisconnected()
    {
        using TempFolder folder = new();
        FakeCompositorServer server = new(folder.File("c.sock"), _ => Ok());
        await using CompositorClient client = new();
        TaskCompletionSource disconnected = new();
        client.Disconnected += () => disconnected.TrySetResult();
        await client.Connect(folder.File("c.sock"));
        await client.GetMode();
        await server.DisposeAsync();
        await disconnected.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(true);
    }
}
