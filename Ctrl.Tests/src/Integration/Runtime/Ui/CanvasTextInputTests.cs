namespace Markwardt.ControlScript.Tests;

/// <summary>The Canvas text input, composition and measuring features a terminal view relies on.</summary>
[Trait("Category", "Slow")]
public sealed class CanvasTextInputTests
{
    private readonly string source = """
        state log = []
        constant measured = []
        state plain = []

        window MainWindow
          Column
            Canvas
              Name: Surface
              Focusable: true
              Width: 200
              Height: 100

              on Draw(canvas)
                constant size = canvas.MeasureText("MMMM", 20, ["Nonexistent", "monospace"])
                measured.Clear()
                measured.Add(size[0])
                measured.Add(size[1])
                canvas.DrawText(0, 0, "hi", #ffffff, 14, "monospace", true, true)

              on KeyDown(event)
                log.Add("key {event.Key}")

              on TextInput(event)
                log.Add("text {event.Text}")

              on Composition(event)
                log.Add("composition {event.Text}")

            Canvas
              Name: Plain
              Focusable: true
              Width: 50
              Height: 50

              on KeyDown(event)
                plain.Add("key {event.Key}")
        """;

    private string[] Log(UiHarness harness, string name = "log")
        => [.. ((ListValue)harness.State(name)).Items.Select(item => item.ToText())];

    [Fact]
    public async Task TypedTextAndCompositionReachACanvasWithTextHandlers()
    {
        await using UiHarness harness = await UiHarness.Script(source);
        await harness.Outline();

        await harness.Input(UiInputKind.Focus, "Surface");
        await harness.Inject(0, window => window.InjectText("ab"));
        await harness.Inject(0, window => window.InjectComposition("x"));

        Assert.Equal(["text ab", "composition x"], Log(harness));
    }

    [Fact]
    public async Task ControlCombinationsProduceKeyEventsButNoText()
    {
        await using UiHarness harness = await UiHarness.Script(source);
        await harness.Outline();

        await harness.Input(UiInputKind.Focus, "Surface");
        await harness.Inject(0, window => window.InjectKeyDown(Key.C, ModifierKey.Control));
        await harness.Inject(0, window => window.InjectText("c"));
        await harness.Inject(0, window => window.InjectKeyUp(Key.C, ModifierKey.Control));
        await harness.Inject(0, window => window.InjectText("d"));

        Assert.Equal(["key C", "text d"], Log(harness));
    }

    [Fact]
    public async Task TabIsDeliveredToTheCanvasInsteadOfMovingTheFocus()
    {
        await using UiHarness harness = await UiHarness.Script(source);
        await harness.Outline();

        await harness.Input(UiInputKind.Focus, "Surface");
        await harness.Press(Key.Tab);

        Assert.Equal(["key Tab"], Log(harness));
        Assert.Empty(Log(harness, "plain"));
    }

    [Fact]
    public async Task MeasureTextReturnsAWidthAndALineHeight()
    {
        await using UiHarness harness = await UiHarness.Script(source);
        await harness.Outline();

        ListValue measured = (ListValue)harness.State("measured");

        Assert.Equal(2, measured.Count);
        Assert.True(double.Parse(measured.Items[0].ToText(), CultureInfo.InvariantCulture) > 4);
        Assert.True(double.Parse(measured.Items[1].ToText(), CultureInfo.InvariantCulture) >= 20);
    }
}
