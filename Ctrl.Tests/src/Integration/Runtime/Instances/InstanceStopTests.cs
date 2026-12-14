namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class InstanceStopTests
{
    [Theory]
    [InlineData("function Main()\n  let n = 0\n  while true\n    n += 1\n\non Stop\n  Log.Information(\"stopped\")\n")]
    [InlineData("function Main()\n  while true\n    try\n      for i in 0..1000000\n        continue\n    catch failure\n      Log.Information(\"caught\")\n\non Stop\n  Log.Information(\"stopped\")\n")]
    [InlineData("timer Spin every 10Milliseconds\n  while true\n    let a = 1\n\non Stop\n  Log.Information(\"stopped\")\n\napplication\n  KeepAlive: true\n")]
    public async Task ALoopThatNeverSuspendsCanBeStopped(string script)
    {
        await using RuntimeFixture fixture = new();
        IInstance instance = await fixture.Start(fixture.Write("Busy.ctrl", script)).WaitAsync(TimeSpan.FromSeconds(30));
        await Task.Delay(500);

        await instance.Stop().AsTask().WaitAsync(TimeSpan.FromSeconds(30));
        InstanceOutcome outcome = await instance.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(InstanceStatus.Stopped, outcome.Status);
        Assert.Equal(0, outcome.ExitCode);
        Assert.Contains(await fixture.Logs(instance), entry => entry.Message == "stopped");
    }

    [Fact]
    public async Task AnOnStopHandlerThatNeverSuspendsDoesNotHoldTheStop()
    {
        await using RuntimeFixture fixture = new();
        IInstance instance = await fixture.Start(fixture.Write("Linger.ctrl", "on Stop\n  while true\n    let a = 1\n\napplication\n  KeepAlive: true\n")).WaitAsync(TimeSpan.FromSeconds(30));

        await instance.Stop().AsTask().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Equal(InstanceStatus.Stopped, instance.Status);
    }

    [Fact]
    public async Task AServiceThatSwallowsCancellationEndsWithTheInstance()
    {
        await using RuntimeFixture fixture = new();
        IInstance instance = await fixture.Start(fixture.Write("Stubborn.ctrl", "service Poll\n  while true\n    try\n      Time.Sleep(5Milliseconds)\n    catch failure\n      Log.Debug(\"ignored\")\n")).WaitAsync(TimeSpan.FromSeconds(30));
        await Task.Delay(200);

        await instance.Stop().AsTask().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Equal(InstanceStatus.Stopped, instance.Status);
    }
}
