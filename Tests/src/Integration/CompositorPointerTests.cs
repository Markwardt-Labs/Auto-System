namespace Markwardt.AutoSystem.Tests;

/// <summary>The touchpad and mouse settings are read from the configuration, changed at run time and reported; the devices themselves are only on real hardware.</summary>
[Trait("Category", "Slow")]
public sealed class CompositorPointerTests
{
    [CompositorFact]
    public async Task TheDefaultsAreTapToClickOnAndNothingElseAndASettingChangesOnlyWhatIsGiven()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        JsonObject start = await raw.Ok("get_pointer");
        Assert.True(start["tap_to_click"]!.GetValue<bool>());
        Assert.False(start["natural_scroll"]!.GetValue<bool>());
        Assert.False(start["left_handed"]!.GetValue<bool>());
        Assert.Equal(0.0, start["pointer_speed"]!.GetValue<double>());
        Assert.Equal(0, start["devices"]!.GetValue<int>());

        await raw.Ok("set_pointer", new JsonObject { ["natural_scroll"] = true, ["pointer_speed"] = 0.5 });
        JsonObject changed = await raw.Ok("get_pointer");
        Assert.True(changed["natural_scroll"]!.GetValue<bool>());
        Assert.True(changed["tap_to_click"]!.GetValue<bool>());
        Assert.Equal(0.5, changed["pointer_speed"]!.GetValue<double>());

        Assert.Equal("bad arguments", await raw.Fails("set_pointer", new JsonObject { ["pointer_speed"] = 3 }));
        Assert.Equal(0.5, (await raw.Ok("get_pointer"))["pointer_speed"]!.GetValue<double>());
    }

    [CompositorFact]
    public async Task TheConfigurationFileSetsTheStartingValues()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", "tap_to_click = false\nnatural_scroll = true\nleft_handed = true\npointer_speed = -0.25");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        JsonObject start = await raw.Ok("get_pointer");
        Assert.False(start["tap_to_click"]!.GetValue<bool>());
        Assert.True(start["natural_scroll"]!.GetValue<bool>());
        Assert.True(start["left_handed"]!.GetValue<bool>());
        Assert.Equal(-0.25, start["pointer_speed"]!.GetValue<double>());
    }
}
