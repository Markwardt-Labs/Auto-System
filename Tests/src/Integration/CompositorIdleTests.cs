namespace Markwardt.AutoSystem.Tests;

/// <summary>An idle computer turns its monitors off and any input turns them on again.</summary>
[Trait("Category", "Slow")]
public sealed class CompositorIdleTests
{
    private static async Task<bool> Enabled(CompositorHarness harness)
        => (await harness.Client.ListOutputs()).All(output => output.Enabled);

    private static async Task Until(Func<Task<bool>> condition)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(15);
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The condition did not hold in time.");
            await Task.Delay(100);
        }
    }

    [CompositorFact]
    public async Task TheMonitorsGoOffAfterTheTimeoutAndComeBackOnInput()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", "idle_timeout = 2");
        Assert.True(await Enabled(harness));

        await Until(async () => !await Enabled(harness));
        await harness.Client.InjectMotion(100, 100);

        Assert.True(await Enabled(harness));
        await Task.Delay(TimeSpan.FromSeconds(1));
        Assert.True(await Enabled(harness));
        await Until(async () => !await Enabled(harness));
    }

    [CompositorFact]
    public async Task TheTimeoutCanBeChangedWhileRunningAndOnlyWithinAWeek()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        Assert.Equal(900, (await raw.Ok("get_idle"))["seconds"]!.GetValue<int>());
        await raw.Ok("set_idle", new JsonObject { ["seconds"] = 2 });
        Assert.Equal(2, (await raw.Ok("get_idle"))["seconds"]!.GetValue<int>());
        await Until(async () => !await Enabled(harness));
        await harness.Client.InjectMotion(100, 100);

        await raw.Ok("set_idle", new JsonObject { ["seconds"] = 0 });
        await Task.Delay(TimeSpan.FromSeconds(3));
        Assert.True(await Enabled(harness));

        Assert.Equal("bad arguments", await raw.Fails("set_idle", new JsonObject { ["seconds"] = -1 }));
        Assert.Equal("bad arguments", await raw.Fails("set_idle", new JsonObject { ["seconds"] = 999999 }));
    }

    [CompositorFact]
    public async Task ATimeoutOfZeroKeepsTheMonitorsOn()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", "idle_timeout = 0");

        await Task.Delay(TimeSpan.FromSeconds(3));

        Assert.True(await Enabled(harness));
    }

    [CompositorFact]
    public async Task AMonitorThatIsOffIsWokenByANotification()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", "idle_timeout = 2");
        await Until(async () => !await Enabled(harness));

        await harness.Client.Notify("Done", "The task finished");

        Assert.True(await Enabled(harness));
    }

    [CompositorFact]
    public async Task StayingAwakeKeepsTheMonitorsOnUntilItEndsOrItsTimeIsUp()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", "idle_timeout = 2");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        await raw.Ok("set_awake", new JsonObject { ["enabled"] = true });
        Assert.True((await raw.Ok("get_awake"))["enabled"]!.GetValue<bool>());
        await Task.Delay(TimeSpan.FromSeconds(5));
        Assert.True(await Enabled(harness));

        await raw.Ok("set_awake", new JsonObject { ["enabled"] = true, ["seconds"] = 3 });
        await Until(async () => !(await raw.Ok("get_awake"))["enabled"]!.GetValue<bool>());
        await Until(async () => !await Enabled(harness));

        await harness.Client.InjectMotion(100, 100);
        await raw.Ok("set_awake", new JsonObject { ["enabled"] = true });
        await raw.Ok("set_awake", new JsonObject { ["enabled"] = false });
        await Until(async () => !await Enabled(harness));
    }

    [CompositorFact]
    public async Task TheScreensCanBeBlankedAtOnceAndAnyInputWakesThem()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", "idle_timeout = 600");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        Assert.True(await Enabled(harness));

        await raw.Ok("blank_screens");
        Assert.False(await Enabled(harness));

        await harness.Client.InjectMotion(100, 100);
        Assert.True(await Enabled(harness));
    }
}
