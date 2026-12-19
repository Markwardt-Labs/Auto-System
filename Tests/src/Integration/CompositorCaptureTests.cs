namespace Markwardt.AutoSystem.Tests;

/// <summary>Other programs can capture the screen through the wlr-screencopy protocol, which is what screen recorders use.</summary>
[Trait("Category", "Slow")]
public sealed class CompositorCaptureTests
{
    [CompositorFact("grim")]
    public async Task AProgramCanCaptureTheScreenThroughTheProtocol()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");
        harness.StartClient("--app-id", "test.capture", "--title", "Capture", "--color", "3366cc");
        await harness.WaitForWindow(window => window.AppId == "test.capture");
        await Task.Delay(500);

        System.Diagnostics.Process grim = harness.StartProgram(null, "grim", "/run/autosys/grim.png");
        await grim.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));

        Assert.True(grim.ExitCode == 0, await grim.StandardError.ReadToEndAsync() + harness.Log);
        PngImage picture = PngImage.Load(Path.Combine(harness.RunDirectory, "grim.png"));
        Assert.Equal(1280, picture.Width);
        Assert.Equal(720, picture.Height);
        Assert.Equal("3366CC", picture.Pixel(640, 360));
    }

    [CompositorFact("wf-recorder")]
    public async Task ARecorderThatIsInterruptedLeavesAVideoFile()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");
        harness.StartClient("--app-id", "test.capture", "--title", "Capture", "--color", "3366cc");
        await harness.WaitForWindow(window => window.AppId == "test.capture");

        System.Diagnostics.Process recorder = harness.StartProgram(null, "timeout", "-s", "INT", "10", "wf-recorder", "-f", "/run/autosys/recording.mp4");
        Task exited = recorder.WaitForExitAsync();
        DateTime deadline = DateTime.UtcNow.AddSeconds(45);
        while (!exited.IsCompleted && DateTime.UtcNow < deadline)
        {
            await Task.Delay(500);
            await harness.Client.Notify("Tick", "A change on the screen gives a recorder the frame it ends on");
        }

        Assert.True(exited.IsCompleted, "The recorder did not end after the interrupt.");

        string error = await recorder.StandardError.ReadToEndAsync();
        string file = Path.Combine(harness.RunDirectory, "recording.mp4");
        Assert.True(File.Exists(file) && new FileInfo(file).Length > 2000, error + harness.Log);
    }
}
