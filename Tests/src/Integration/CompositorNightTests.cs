namespace Markwardt.AutoSystem.Tests;

/// <summary>The night light is remembered by the compositor and applied to the screens that can change their colour.</summary>
[Trait("Category", "Slow")]
public sealed class CompositorNightTests
{
    [CompositorFact]
    public async Task ATemperatureIsRememberedAndOnlyScreensWithAColourRampAreCounted()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        JsonObject start = await raw.Ok("get_night");
        Assert.Equal(6500, start["kelvin"]!.GetValue<int>());
        Assert.Equal(0, start["supported"]!.GetValue<int>());

        JsonObject set = await raw.Ok("set_night", new JsonObject { ["kelvin"] = 3400 });
        Assert.Equal(0, set["applied"]!.GetValue<int>());
        Assert.Equal(3400, (await raw.Ok("get_night"))["kelvin"]!.GetValue<int>());

        await raw.Ok("set_night", new JsonObject { ["kelvin"] = 6500 });
        Assert.Equal(6500, (await raw.Ok("get_night"))["kelvin"]!.GetValue<int>());
    }

    [CompositorFact]
    public async Task ATemperatureOutsideWhatAScreenCanShowIsRefused()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        Assert.Equal("bad arguments", await raw.Fails("set_night", new JsonObject { ["kelvin"] = 200 }));
        Assert.Equal("bad arguments", await raw.Fails("set_night", new JsonObject { ["kelvin"] = 90000 }));
    }
}
