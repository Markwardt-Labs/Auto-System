namespace Markwardt.AutoSystem.Tests;

/// <summary>A computer left alone with its screens off suspends after the set time, on battery or always, and any use cancels it.</summary>
[Trait("Category", "Slow")]
public sealed class CompositorSuspendTests
{
    [CompositorFact]
    public async Task TheMachineSuspendsAfterTheScreensWentDarkForTheSetTime()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", "primary = HEADLESS-1\nsuspend_command = touch /run/autosys/suspended");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        string marker = Path.Combine(harness.RunDirectory, "suspended");

        JsonObject initial = await raw.Ok("get_suspend");
        Assert.Equal(0, initial["seconds"]!.GetValue<int>());

        await raw.Ok("set_suspend", new JsonObject { ["seconds"] = 3600, ["always"] = true });
        JsonObject changed = await raw.Ok("get_suspend");
        Assert.Equal(3600, changed["seconds"]!.GetValue<int>());
        Assert.True(changed["always"]!.GetValue<bool>());

        await raw.Ok("set_suspend", new JsonObject { ["seconds"] = 1, ["always"] = true });
        await raw.Ok("blank_screens");
        await harness.Client.InjectKey("shift");
        await Task.Delay(2500);
        Assert.False(File.Exists(marker));

        await raw.Ok("blank_screens");
        DateTime deadline = DateTime.UtcNow.AddSeconds(10);
        while (!File.Exists(marker))
        {
            Assert.True(DateTime.UtcNow < deadline, $"The machine did not suspend. Log:\n{harness.Log}");
            await Task.Delay(250);
        }
    }

    [CompositorFact]
    public async Task WithoutAlwaysAMachineOnMainsPowerKeepsRunning()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", "primary = HEADLESS-1\nsuspend_command = touch /run/autosys/suspended\nsuspend_timeout = 1\nsuspend_always = false");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        Assert.Equal(1, (await raw.Ok("get_suspend"))["seconds"]!.GetValue<int>());
        await raw.Ok("blank_screens");
        await Task.Delay(3000);
        bool onBattery = Directory.GetDirectories("/sys/class/power_supply", "BAT*")
            .Any(path => File.ReadAllText(Path.Combine(path, "status")).StartsWith("Discharging", StringComparison.Ordinal));
        if (!onBattery)
        {
            Assert.False(File.Exists(Path.Combine(harness.RunDirectory, "suspended")));
        }
    }
}
