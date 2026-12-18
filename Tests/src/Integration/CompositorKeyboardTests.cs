namespace Markwardt.AutoSystem.Tests;

/// <summary>The keyboard layout can be changed while the compositor runs.</summary>
[Trait("Category", "Slow")]
public sealed class CompositorKeyboardTests
{
    [CompositorFact]
    public async Task TheLayoutChangesAtOnceAndAnUnknownOneIsRefusedWithoutChangingIt()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", "xkb_layout = us\nxkb_variant = \nxkb_options = ");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        Assert.Equal("us", (await raw.Ok("get_keyboard"))["layout"]!.GetValue<string>());

        await raw.Ok("set_keyboard", new JsonObject { ["layout"] = "de", ["variant"] = "nodeadkeys" });
        JsonObject now = await raw.Ok("get_keyboard");
        Assert.Equal("de", now["layout"]!.GetValue<string>());
        Assert.Equal("nodeadkeys", now["variant"]!.GetValue<string>());

        await raw.Ok("set_keyboard", new JsonObject { ["layout"] = "us,de", ["options"] = "grp:alt_shift_toggle" });
        Assert.Equal("grp:alt_shift_toggle", (await raw.Ok("get_keyboard"))["options"]!.GetValue<string>());

        Assert.Equal("unknown keyboard layout", await raw.Fails("set_keyboard", new JsonObject { ["layout"] = "zz_not_a_layout" }));
        Assert.Equal("us,de", (await raw.Ok("get_keyboard"))["layout"]!.GetValue<string>());
        Assert.Equal("bad arguments", await raw.Fails("set_keyboard"));
    }
}
