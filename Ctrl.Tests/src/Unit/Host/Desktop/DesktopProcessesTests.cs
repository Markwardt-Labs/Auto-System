namespace Markwardt.ControlScript.Tests;

public sealed class DesktopProcessesTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    public void Dispose()
        => folder.Dispose();

    private void Write(int processId, string content)
    {
        string directory = folder.Combine("proc", processId.ToString(CultureInfo.InvariantCulture));
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "cmdline"), content);
    }

    [Fact]
    public void ArgumentsAreJoinedBySpaces()
    {
        Write(10, "/usr/bin/gedit\0--new-window\0file.txt\0");
        Assert.Equal("/usr/bin/gedit --new-window file.txt", new DesktopProcesses(folder.Path).CommandLine(10));
    }

    [Fact]
    public void AnEmptyCommandLineIsNull()
    {
        Write(11, string.Empty);
        Assert.Null(new DesktopProcesses(folder.Path).CommandLine(11));
    }

    [Fact]
    public void AMissingProcessIsNull()
        => Assert.Null(new DesktopProcesses(folder.Path).CommandLine(12345));

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void InvalidIdsAreNull(int processId)
        => Assert.Null(new DesktopProcesses(folder.Path).CommandLine(processId));

    [Fact]
    public void TheOwnProcessIdIsTheCurrentProcess()
        => Assert.Equal(Environment.ProcessId, new DesktopProcesses().OwnProcessId);

    [Fact]
    public void TheRealProcFolderIsReadByDefault()
        => Assert.False(string.IsNullOrWhiteSpace(new DesktopProcesses().CommandLine(Environment.ProcessId)));
}
