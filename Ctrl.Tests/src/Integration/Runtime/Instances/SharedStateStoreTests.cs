namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class SharedStateStoreTests
{
    private string Script(string name, string initial)
        => $"application\n  Name: \"{name}\"\n\nstate level = {initial} shared \"demo/level\"\n\nfunction Main()\n  Print(\"level={{level}}\")\n";

    [Fact]
    public async Task TheFirstScriptStoresTheInitializerAndLaterScriptsLoadIt()
    {
        await using RuntimeFixture fixture = new();

        InstanceOutcome first = await fixture.Run(fixture.Write("First.ctrl", Script("First", "5")));
        IInstance later = await fixture.Start(fixture.Write("Later.ctrl", Script("Later", "7")));
        await later.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(InstanceStatus.Stopped, first.Status);
        Assert.Null(first.Error);
        Assert.Contains(await fixture.Logs(later), entry => entry.Message == "level=5");
    }

    [Fact]
    public async Task TheSharedStoreReaderExampleStartsBeforeTheWriterHasRun()
    {
        await using RuntimeFixture fixture = new();
        IInstance instance = await fixture.Start(Path.Combine(RuntimeFixture.Examples(), "Language", "SharedStoreReader.ctrl"));

        await fixture.WaitFor(() => instance.Status is InstanceStatus.Running or InstanceStatus.Failed);

        Assert.Equal(InstanceStatus.Running, instance.Status);
        await instance.Stop();
    }
}
