namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class SharedStateStoreTests
{
    private string Script(string name, string permissions, string initial)
        => $"application\n  Name: \"{name}\"\n  Permissions: [{permissions}]\n\nstate level = {initial} shared \"demo/level\"\n\nfunction Main()\n  Print(\"level={{level}}\")\n";

    [Fact]
    public async Task AReadOnlyScriptStartsWithTheInitializerAsALocalFallbackWhenTheKeyIsAbsent()
    {
        await using RuntimeFixture fixture = new();
        IInstance instance = await fixture.Start(fixture.Write("Reader.ctrl", Script("Reader", ".ReadStore", "5")));

        InstanceOutcome outcome = await instance.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(InstanceStatus.Stopped, outcome.Status);
        Assert.Null(outcome.Error);
        Assert.Contains(await fixture.Logs(instance), entry => entry.Message == "level=5");
    }

    [Fact]
    public async Task AReadOnlyScriptNeverWritesTheInitializerButAWriterStoresItAndTheReaderThenLoadsIt()
    {
        await using RuntimeFixture fixture = new();

        InstanceOutcome reader = await fixture.Run(fixture.Write("Reader.ctrl", Script("Reader", ".ReadStore", "5")));
        Assert.Equal(InstanceStatus.Stopped, reader.Status);
        IInstance probe = await fixture.Start(fixture.Write("Probe.ctrl", "application\n  Name: \"Probe\"\n  Permissions: [.ReadStore]\n\nfunction Main()\n  let stored = DataStore.Get(\"demo/level\")\n  Print(\"stored={stored}\")\n"));
        await probe.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Contains(await fixture.Logs(probe), entry => entry.Message == "stored=null");

        InstanceOutcome writer = await fixture.Run(fixture.Write("Writer.ctrl", Script("Writer", ".ReadStore, .WriteStore", "7")));
        Assert.Equal(InstanceStatus.Stopped, writer.Status);
        IInstance later = await fixture.Start(fixture.Write("Reader2.ctrl", Script("ReaderTwo", ".ReadStore", "5")));
        await later.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Contains(await fixture.Logs(later), entry => entry.Message == "level=7");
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
