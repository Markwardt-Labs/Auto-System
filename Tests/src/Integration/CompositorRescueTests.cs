namespace Markwardt.AutoSystem.Tests;

[Trait("Category", "Slow")]
public sealed class CompositorRescueTests
{
    private static string Config => "primary = HEADLESS-1\nrescue = exec /work/.build/cbuild/autosys-test-client --app-id auto-system.rescue --title Rescue --color 123456";

    [CompositorFact]
    public async Task SuperEscapeOpensTheRescueWindowAndComesBackToIt()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", Config);
        harness.StartClient("--app-id", "test.a", "--title", "A", "--color", "cc3333");
        await harness.WaitForWindow(w => w.AppId == "test.a");

        await Open(harness);
        WindowInfo rescue = await harness.WaitForWindow(w => w.AppId == "auto-system.rescue" && w.Focused);
        Assert.Equal(DesktopMode.App, await harness.Client.GetMode());

        await harness.Client.SetMode(DesktopMode.Control);
        await Open(harness);
        await harness.WaitForWindow(w => w.Id == rescue.Id && w.Focused);
        Assert.Equal(DesktopMode.App, await harness.Client.GetMode());
        Assert.Single(await harness.Client.ListWindows(), w => w.AppId == "auto-system.rescue");
    }

    [CompositorFact]
    public async Task TheRescueWindowStaysClosedWhileTheScreenIsLocked()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", Config);
        await harness.Client.Lock();

        await Open(harness);
        await Task.Delay(TimeSpan.FromSeconds(1.5));

        Assert.DoesNotContain(await harness.Client.ListWindows(), w => w.AppId == "auto-system.rescue");
    }

    [CompositorFact]
    public async Task AShellThatKeepsStoppingBringsUpTheRescueWindowOnce()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", Config, "false");

        WindowInfo rescue = await harness.WaitForWindow(w => w.AppId == "auto-system.rescue", 30);
        await harness.Client.Close(rescue.Id);
        await Task.Delay(TimeSpan.FromSeconds(10));

        Assert.DoesNotContain(await harness.Client.ListWindows(), w => w.AppId == "auto-system.rescue");
    }

    private async Task Open(CompositorHarness harness)
    {
        await harness.Client.InjectKey("super", "press");
        await harness.Client.InjectKey("esc");
        await harness.Client.InjectKey("super", "release");
    }
}
