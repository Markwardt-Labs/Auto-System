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
}
