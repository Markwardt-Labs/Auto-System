namespace Markwardt.ControlScript.Tests;

public sealed class InstanceStartTests
{
    [Fact]
    public async Task GreetingPrintsAndEndsWithExitCodeZero()
    {
        await using RuntimeFixture fixture = new();
        IInstance instance = await fixture.Start(Path.Combine(RuntimeFixture.Examples(), "Greeting.ctrl"), "--name", "Ada", "--shout");
        InstanceOutcome outcome = await instance.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(InstanceStatus.Stopped, outcome.Status);
        Assert.Equal(0, outcome.ExitCode);
        IReadOnlyList<LogEntry> logs = await fixture.Logs(instance);
        Assert.Contains(logs, entry => entry.Message == "HELLO, ADA!");
    }

    [Fact]
    public async Task AFailureOfMainThatIsNotAScriptErrorStillFailsTheInstance()
    {
        await using RuntimeFixture fixture = new();
        fixture.Extra.Add(registry => registry.Function("Probe", "Exhaust()", "Fails the way running out of memory does.", _ => throw new OutOfMemoryException()));
        string file = fixture.Write("Exhaust.ctrl", "function Main()\n  Probe.Exhaust()\n");

        IInstance instance = await fixture.Start(file);
        InstanceOutcome outcome = await instance.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(InstanceStatus.Failed, outcome.Status);
        Assert.Equal(1, outcome.ExitCode);
        Assert.Contains("ran out of memory", outcome.Error!.Message);
    }

    [Fact]
    public async Task LosingTheDisplayFailsAnInstanceWithWindows()
    {
        await using RuntimeFixture fixture = new();
        WindowHostProvider hosts = new();
        fixture.Options = fixture.Options with { Hosts = hosts };
        string windowed = fixture.Write("Windowed.ctrl", "window Main\n  Text \"hello\"\n");
        string windowless = fixture.Write("Windowless.ctrl", "function Main()\n  Time.Sleep(60Seconds)\n");
        IInstance shown = await fixture.Start(windowed);
        IInstance hidden = await fixture.Start(windowless);
        await fixture.WaitFor(() => shown.WindowCount == 1);

        ((IOffscreenPlatform)hosts.Get(true).Platform).Lose();
        InstanceOutcome outcome = await shown.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(InstanceStatus.Failed, outcome.Status);
        Assert.Equal(1, outcome.ExitCode);
        Assert.Contains("display was lost", outcome.Error!.Message);
        Assert.Equal(InstanceStatus.Running, hidden.Status);
    }
}
