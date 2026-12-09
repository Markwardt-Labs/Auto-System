namespace Markwardt.ControlScript.Tests;

[Collection("Display")]
[Trait("Category", "Display")]
[Trait("Category", "Slow")]
public sealed class DisplayUiRuntimeTests
{
    private UiHarnessOptions Display()
        => new() { UseDisplay = true };

    private async Task<(UiHarness Harness, SdlEventPusher Pusher)> Start(string script)
    {
        UiHarness harness = await UiHarness.Script(script, Display());
        return (harness, new SdlEventPusher(harness.DisplayWindow().Id));
    }

    private async Task ClickNode(UiHarness harness, SdlEventPusher pusher, string name)
    {
        await harness.Outline();
        SceneNode node = harness.Node(name);
        pusher.Click(node.Bounds.X + (node.Bounds.Width / 2), node.Bounds.Y + (node.Bounds.Height / 2));
        await harness.Settle();
        await harness.Runtime.Inspector.WaitFor(() => true);
    }

    [DisplayFact]
    public async Task AScriptWindowOpensOnTheRealDisplayWithItsTitleAndSize()
    {
        (UiHarness harness, SdlEventPusher pusher) = await Start("""
            window MainWindow
              Title: "Display window"
              Width: 300
              Height: 200
              Column
                Text "x"
            """);
        await using (harness)
        using (pusher)
        {
            Assert.Equal("Display window", harness.DisplayWindow().Title);
            Assert.Equal(300, harness.DisplayWindow().Width);
            Assert.Equal(200, harness.DisplayWindow().Height);
            Assert.False(harness.Windows.Platform.IsHeadless);
        }
    }

    [DisplayFact]
    public async Task ARealClickRunsTheHandlerAndTheScreenChanges()
    {
        (UiHarness harness, SdlEventPusher pusher) = await Start("""
            state count = 0

            window MainWindow
              Width: 280
              Height: 160
              Column
                Padding: 16
                Text "Count: {count}"
                Button "Bump" => count += 1
            """);
        await using (harness)
        using (pusher)
        {
            byte[] before = (await harness.Screenshot()).ToArray();
            await ClickNode(harness, pusher, "BumpButton");
            await harness.Runtime.Inspector.WaitFor(() => ((IntegerValue)harness.State("count")).Value == 1);
            byte[] after = (await harness.Screenshot()).ToArray();

            Assert.Equal(1, ((IntegerValue)harness.State("count")).Value);
            Assert.False(before.AsSpan().SequenceEqual(after));
        }
    }

    [DisplayFact]
    public async Task ARealScreenshotIsNotBlank()
    {
        (UiHarness harness, SdlEventPusher pusher) = await Start("""
            window MainWindow
              Width: 240
              Height: 120
              Column
                Padding: 12
                Button "Hello"
                Text "world"
            """);
        await using (harness)
        using (pusher)
        {
            ReadOnlyMemory<byte> png = await harness.Screenshot();
            using SkiaSharp.SKBitmap bitmap = SkiaSharp.SKBitmap.Decode(png.Span);
            HashSet<uint> colors = [];
            for (int y = 0; y < bitmap.Height; y += 2)
            {
                for (int x = 0; x < bitmap.Width; x += 2)
                {
                    colors.Add((uint)bitmap.GetPixel(x, y));
                }
            }

            Assert.True(colors.Count > 3);
        }
    }

    [DisplayFact]
    public async Task TypingOnTheRealKeyboardPathWritesBackTheBinding()
    {
        (UiHarness harness, SdlEventPusher pusher) = await Start("""
            state query = ""

            window MainWindow
              Column
                Input
                  Name: Box
                  Value <=> query
            """);
        await using (harness)
        using (pusher)
        {
            await ClickNode(harness, pusher, "Box");
            pusher.Text("hello");
            await harness.Runtime.Inspector.WaitFor(() => ((StringValue)harness.State("query")).Text == "hello");

            Assert.Equal("hello", ((StringValue)harness.State("query")).Text);
        }
    }

    [DisplayFact]
    public async Task AShortcutKeyRunsTheScriptOnTheRealDisplay()
    {
        (UiHarness harness, SdlEventPusher pusher) = await Start("""
            state count = 0

            window MainWindow
              shortcut Key.N with ModifierKey.Control => count += 1
              Column
                Text "{count}"
            """);
        await using (harness)
        using (pusher)
        {
            pusher.Key(SDL3.SDL.Keycode.N, SDL3.SDL.Keymod.LCtrl);
            await harness.Runtime.Inspector.WaitFor(() => ((IntegerValue)harness.State("count")).Value == 1);

            Assert.Equal(1, ((IntegerValue)harness.State("count")).Value);
        }
    }

    [DisplayFact]
    public async Task ABoundTitleAndSizeFollowTheStateOnTheRealWindow()
    {
        (UiHarness harness, SdlEventPusher pusher) = await Start("""
            state count = 0

            function Bump() => count += 1

            window MainWindow
              Title: "N {count}"
              Width: 300 + count * 10
              Height: 200
              Column
                Text "x"
            """);
        await using (harness)
        using (pusher)
        {
            await harness.Call("Bump");
            await harness.Runtime.Inspector.WaitFor(() => harness.DisplayWindow().Title == "N 1");

            Assert.Equal("N 1", harness.DisplayWindow().Title);
            Assert.True(await harness.Runtime.Inspector.WaitFor(() => harness.DisplayWindow().Width == 310));
        }
    }

    [DisplayFact]
    public async Task TheCloseRequestOfTheDisplayRunsTheCloseHandlerAndClosesTheWindow()
    {
        (UiHarness harness, SdlEventPusher pusher) = await Start("""
            state log = []

            window MainWindow
              on Close => log.Add("closing")
              Column
                Text "x"
            """);
        await using (harness)
        using (pusher)
        {
            pusher.CloseRequest();
            Assert.True(await harness.Runtime.Inspector.WaitFor(() => harness.Runtime.Windows.Registry.Windows.Count == 0));
            Assert.Equal(["closing"], ((ListValue)harness.State("log")).Items.Select(item => item.ToText()));
        }
    }

    [DisplayFact]
    public async Task ClosingTheLastWindowRaisesLastWindowClosedOnTheRealDisplay()
    {
        (UiHarness harness, SdlEventPusher pusher) = await Start("""
            window MainWindow
              Column
                Button "Quit" => MainWindow.Close()
            """);
        await using (harness)
        using (pusher)
        {
            List<WindowRegistryEvent> events = [];
            harness.Runtime.Windows.Registry.LastWindowClosed += events.Add;
            await ClickNode(harness, pusher, "QuitButton");
            Assert.True(await harness.Runtime.Inspector.WaitFor(() => events.Count == 1));
            Assert.True(events[0].ShouldStop);
        }
    }

    [DisplayFact]
    public async Task ASecondWindowOpensAndClosesThroughItsHandle()
    {
        (UiHarness harness, SdlEventPusher pusher) = await Start("""
            state handle = null

            window Editor hidden
              Title: "Editor"
              Column
                Text "editor"

            window MainWindow
              Column
                Button "Open" => handle = Editor.Open()
                Button "Close editor" => handle.Close()
            """);
        await using (harness)
        using (pusher)
        {
            await ClickNode(harness, pusher, "OpenButton");
            Assert.True(await harness.Runtime.Inspector.WaitFor(() => harness.Windows.Platform.Windows.Count == 2));
            await ClickNode(harness, pusher, "CloseEditorButton");
            Assert.True(await harness.Runtime.Inspector.WaitFor(() => harness.Runtime.Windows.Registry.Windows.Count == 1));
        }
    }

    [DisplayFact]
    public async Task TheClipboardFunctionsRoundTripThroughTheRealClipboard()
    {
        (UiHarness harness, SdlEventPusher pusher) = await Start("""
            state log = []

            window MainWindow
              Column
                Button "Go"
                  on Click
                    Desktop.Clipboard.Write("from the script")
                    log.Add(Desktop.Clipboard.Read())
            """);
        await using (harness)
        using (pusher)
        {
            await ClickNode(harness, pusher, "GoButton");
            Assert.True(await harness.Runtime.Inspector.WaitFor(() => ((ListValue)harness.State("log")).Count == 1));
            Assert.Equal(["from the script"], ((ListValue)harness.State("log")).Items.Select(item => item.ToText()));
        }
    }

    [DisplayFact]
    public async Task TheCounterExampleCountsRealClicks()
    {
        await using UiHarness harness = await UiHarness.Example("Counter.ctrl", Display());
        using SdlEventPusher pusher = new(harness.DisplayWindow().Id);

        await ClickNode(harness, pusher, "PlusButton");
        await ClickNode(harness, pusher, "PlusButton");
        await ClickNode(harness, pusher, "MinusButton");

        Assert.True(await harness.Runtime.Inspector.WaitFor(() => ((IntegerValue)harness.State("count")).Value == 1));
    }

    [DisplayFact]
    public async Task TheTodoExampleAddsAnItemFromTheKeyboard()
    {
        await using UiHarness harness = await UiHarness.Example("Todo.ctrl", Display());
        using SdlEventPusher pusher = new(harness.DisplayWindow().Id);

        await ClickNode(harness, pusher, "DraftInput");
        pusher.Text("Buy milk");
        await harness.Runtime.Inspector.WaitFor(() => ((StringValue)harness.State("draft")).Text == "Buy milk");
        pusher.Key(SDL3.SDL.Keycode.Return);

        Assert.True(await harness.Runtime.Inspector.WaitFor(() => ((ListValue)harness.State("todos")).Count == 1));
        Assert.True(await harness.Runtime.Inspector.WaitFor(() => harness.DisplayWindow().Title == "Todos (1 left)"));
    }

    [DisplayFact]
    public async Task ThemeSwitchesRepaintTheRealWindow()
    {
        (UiHarness harness, SdlEventPusher pusher) = await Start("""
            window MainWindow
              Width: 200
              Height: 100
              Column
                Button "Light" => UserInterface.SetTheme(Light)
            """);
        await using (harness)
        using (pusher)
        {
            byte[] dark = (await harness.Screenshot()).ToArray();
            await ClickNode(harness, pusher, "LightButton");
            await harness.Runtime.Inspector.WaitFor(() => harness.Runtime.Themes.Active.Name == "Light");
            byte[] light = (await harness.Screenshot()).ToArray();

            Assert.False(dark.AsSpan().SequenceEqual(light));
        }
    }

    [DisplayFact]
    public async Task InjectedInputThroughTheInspectorIsRefusedOnARealDisplay()
    {
        (UiHarness harness, SdlEventPusher pusher) = await Start("""
            window MainWindow
              Column
                Button "Go"
            """);
        await using (harness)
        using (pusher)
        {
            ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await harness.Click("GoButton"));
            Assert.Equal("UnsupportedError", exception.Error.Kind.Name);
        }
    }
}
