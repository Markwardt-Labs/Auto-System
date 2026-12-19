namespace Markwardt.AutoSystem.Tests;

/// <summary>A window can be put in a half of its monitor, maximized or restored by name, which is what the query box does for "snap left".</summary>
[Trait("Category", "Slow")]
public sealed class CompositorSnapTests
{
    [CompositorFact]
    public async Task AWindowSnapsToAHalfAndComesBack()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");
        harness.StartClient("--app-id", "test.snap", "--title", "Snap", "--color", "3366cc");
        WindowInfo window = await harness.WaitForWindow(window => window.AppId == "test.snap");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        await raw.Ok("snap", new JsonObject { ["window"] = window.Id, ["side"] = "left" });
        WindowInfo left = await harness.WaitForWindow(info => info.Id == window.Id && info.Width == 640);
        Assert.Equal(0, left.X);
        Assert.Equal(640, left.Width);

        await raw.Ok("snap", new JsonObject { ["window"] = window.Id, ["side"] = "right" });
        WindowInfo right = await harness.WaitForWindow(info => info.Id == window.Id && info.X == 640 && info.Width == 640);
        Assert.Equal(640, right.X);
        Assert.Equal(640, right.Width);

        await raw.Ok("snap", new JsonObject { ["window"] = window.Id, ["side"] = "up" });
        Assert.True((await harness.Get(window.Id)).Maximized);

        Assert.Equal("bad arguments", await raw.Fails("snap", new JsonObject { ["window"] = window.Id, ["side"] = "sideways" }));
    }
}
