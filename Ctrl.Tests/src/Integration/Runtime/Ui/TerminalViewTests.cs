namespace Markwardt.ControlScript.Tests;

/// <summary>Runs Examples/Terminal.ctrl offscreen on a real pseudo-terminal and types into its TerminalView.</summary>
[Trait("Category", "Slow")]
public sealed class TerminalViewTests
{
    private readonly TimeSpan patience = TimeSpan.FromSeconds(20);

    private UiHarnessOptions Options()
        => new() { Grant = new PermissionGrant { Permissions = new HashSet<string> { "Shell", "ClipboardRead", "ClipboardWrite" }, ApplicationName = "Terminal" } };

    private string Screen(UiHarness harness)
        => string.Join('\n', ((TerminalSessionValue)harness.State("session")).Session.Snapshot().Lines.Select(line => string.Concat(line.Runs.Select(run => run.Text))));

    private async Task Until(UiHarness harness, Func<string, bool> condition)
    {
        DateTime end = DateTime.UtcNow + patience;
        while (!condition(Screen(harness)) && DateTime.UtcNow < end)
        {
            await Task.Delay(50);
            await harness.Settle();
        }

        Assert.True(condition(Screen(harness)), Screen(harness));
    }

    [PtyFact]
    public async Task TypedTextReachesTheShellAndTheOutputIsDrawn()
    {
        await using UiHarness harness = await UiHarness.Example("Terminal.ctrl", Options());

        await Until(harness, screen => screen.Contains('$', StringComparison.Ordinal));
        await harness.Type("Screen", "echo marker-$((20+22))", replace: false);
        await harness.Press(Key.Enter);
        await Until(harness, screen => screen.Contains("marker-42", StringComparison.Ordinal));

        await harness.Outline();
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

        Assert.True(colors.Count > 4);
    }

    [PtyFact]
    public async Task TheViewFitsTheSessionToItsCanvas()
    {
        await using UiHarness harness = await UiHarness.Example("Terminal.ctrl", Options());

        ITerminalSession session = ((TerminalSessionValue)harness.State("session")).Session;
        await Until(harness, _ => session.Columns != 80 || session.Rows != 24);

        Assert.InRange(session.Columns, 40, 200);
        Assert.InRange(session.Rows, 10, 100);
    }

    [PtyFact]
    public async Task TheWheelScrollsTheHistory()
    {
        await using UiHarness harness = await UiHarness.Example("Terminal.ctrl", Options());

        await Until(harness, screen => screen.Contains('$', StringComparison.Ordinal));
        await harness.Type("Screen", "seq 1 200", replace: false);
        await harness.Press(Key.Enter);
        await Until(harness, screen => screen.Contains("200", StringComparison.Ordinal));
        ITerminalSession session = ((TerminalSessionValue)harness.State("session")).Session;
        Assert.Equal(0, session.Snapshot().ScrollOffset);

        await harness.Runtime.Inspector.Input(harness.WindowInstance(), new UiInputAction { Kind = UiInputKind.Scroll, Target = "Screen", DeltaY = 5 });
        await harness.Settle();

        Assert.Equal(15, session.Snapshot().ScrollOffset);
    }
}
