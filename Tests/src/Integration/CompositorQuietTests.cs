namespace Markwardt.AutoSystem.Tests;

/// <summary>Do not disturb keeps toasts away, the shell still hears of every notification, and urgent ones get through.</summary>
[Trait("Category", "Slow")]
public sealed class CompositorQuietTests
{
    private static async Task<string> TopCentre(CompositorHarness harness, string name)
    {
        await harness.Client.Screenshot($"/run/autosys/{name}.png", "HEADLESS-1");
        return PngImage.Load(Path.Combine(harness.RunDirectory, $"{name}.png")).Pixel(640, 16 + 8);
    }

    [CompositorFact]
    public async Task WhileQuietOnlyUrgentNotificationsAreShownAndTheCountComesBackWhenItEnds()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", "primary = HEADLESS-1");
        string wallpaper = Path.Combine(harness.RunDirectory, "quiet-wall.png");
        PngWriter.Solid(wallpaper, 64, 36, 0x20, 0x20, 0x80);
        await harness.Client.SetWallpaper("HEADLESS-1", "/run/autosys/quiet-wall.png");
        await harness.Client.SetMode(DesktopMode.Desktop);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        await raw.Ok("subscribe");

        await raw.Ok("set_quiet", new JsonObject { ["enabled"] = true });
        Assert.True((await raw.Ok("get_quiet"))["enabled"]!.GetValue<bool>());
        await raw.Ok("notify", new JsonObject { ["title"] = "Mail", ["body"] = "Two new messages", ["timeout_ms"] = 3000 });
        JsonObject? heard = await raw.NextEvent("notification");
        Assert.Equal("Mail", heard?["title"]?.GetValue<string>());
        Assert.False(heard!["urgent"]!.GetValue<bool>());
        Assert.Equal("202080", await TopCentre(harness, "held"));
        Assert.Equal(1, (await raw.Ok("get_quiet"))["missed"]!.GetValue<int>());

        await raw.Ok("notify", new JsonObject { ["title"] = "Battery almost empty", ["body"] = "5% left", ["timeout_ms"] = 3000, ["urgent"] = true });
        Assert.NotEqual("202080", await TopCentre(harness, "urgent"));

        await raw.Ok("set_quiet", new JsonObject { ["enabled"] = false });
        JsonObject? ended = await raw.NextEvent("quiet");
        Assert.False(ended!["enabled"]!.GetValue<bool>());
        Assert.Equal(1, ended["missed"]!.GetValue<int>());
        Assert.False((await raw.Ok("get_quiet"))["enabled"]!.GetValue<bool>());
    }

    [CompositorFact]
    public async Task AQuietTimeThatRunsOutEndsByItself()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", "primary = HEADLESS-1");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        await raw.Ok("subscribe");

        await raw.Ok("set_quiet", new JsonObject { ["enabled"] = true, ["seconds"] = 2 });
        Assert.True((await raw.Ok("get_quiet"))["enabled"]!.GetValue<bool>());
        Assert.NotNull(await raw.NextEvent("quiet"));

        JsonObject? ended = await raw.NextEvent("quiet", 8000);
        Assert.False(ended!["enabled"]!.GetValue<bool>());
        Assert.False((await raw.Ok("get_quiet"))["enabled"]!.GetValue<bool>());
    }
}
