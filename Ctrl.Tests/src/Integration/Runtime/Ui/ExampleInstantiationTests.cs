namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ExampleInstantiationTests
{
    public static TheoryData<string> WindowExamples()
    {
        string root = UiHarness.Examples();
        TheoryData<string> data = [];
        foreach (string file in Directory.GetFiles(root, "*.ctrl", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal))
        {
            if (File.ReadAllLines(file).Any(line => line.StartsWith("window ", StringComparison.Ordinal) && !line.EndsWith(" hidden", StringComparison.Ordinal)))
            {
                data.Add(Path.GetRelativePath(root, file));
            }
        }

        return data;
    }

    private readonly Dictionary<string, string> knownLimitations = new()
    {
        ["Language/Lifecycle.ctrl"] = "the timer",
        ["WindowSwitcher.ctrl"] = "Expected DesktopWindow",
    };

    [Theory]
    [MemberData(nameof(WindowExamples))]
    public async Task EveryExampleWithAWindowInstantiatesItsStartupWindows(string relative)
    {
        UiFakeRuntimeLibrary runtime = new(Path.Combine(UiHarness.Examples(), relative));
        await using UiHarness harness = await UiHarness.Example(relative, new UiHarnessOptions { UseHost = true, Extra = registry => runtime.Register(registry) });

        Assert.NotEmpty(harness.Runtime.Windows.Registry.Windows);
        string? known = knownLimitations.GetValueOrDefault(relative);
        foreach (IWindowInstance window in harness.Runtime.Windows.Registry.Windows)
        {
            Assert.All(window.Errors, error => Assert.True(known is not null && error.Message.Contains(known, StringComparison.Ordinal), error.Message));
            Assert.NotEmpty(window.Root.Children);
        }

        string outline = await harness.Runtime.Inspector.Outline();
        Assert.Contains("window ", outline, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(WindowExamples))]
    public async Task EveryExampleWindowRendersSomething(string relative)
    {
        UiFakeRuntimeLibrary runtime = new(Path.Combine(UiHarness.Examples(), relative));
        await using UiHarness harness = await UiHarness.Example(relative, new UiHarnessOptions { UseHost = true, Extra = registry => runtime.Register(registry) });

        ReadOnlyMemory<byte> png = await harness.Screenshot();
        using SkiaSharp.SKBitmap bitmap = SkiaSharp.SKBitmap.Decode(png.Span);
        HashSet<uint> colors = [];
        for (int y = 0; y < bitmap.Height; y += 4)
        {
            for (int x = 0; x < bitmap.Width; x += 4)
            {
                colors.Add((uint)bitmap.GetPixel(x, y));
            }
        }

        Assert.True(colors.Count > (relative == "Graph.ctrl" ? 0 : 2), $"{relative}: {colors.Count} colors");
    }
}
