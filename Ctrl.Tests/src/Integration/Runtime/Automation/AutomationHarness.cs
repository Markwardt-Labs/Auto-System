namespace Markwardt.ControlScript.Tests;

internal sealed class AutomationHarness : IAsyncDisposable
{
    private readonly WindowHostProvider hosts = new();

    public TemporaryFolder Folder { get; } = new();

    public string Shots => Folder.Combine("shots");

    public string Write(string name, string content)
    {
        string path = Folder.Combine(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    public async Task<TestReport> Run(string file, string? filter = null, bool live = false, TimeSpan? timeout = null)
        => await new TestRunnerFactory().Create(hosts, Shots).Run(new TestRunRequest { File = file, Filter = filter, Live = live, WallTimeout = timeout ?? TimeSpan.FromSeconds(30) });

    public async Task<TestReport> RunSource(string source, string? filter = null, bool live = false, TimeSpan? timeout = null)
        => await Run(Write($"{Guid.NewGuid():N}.ctrl", source), filter, live, timeout);

    public async ValueTask DisposeAsync()
    {
        await hosts.DisposeAsync();
        Folder.Dispose();
    }
}
