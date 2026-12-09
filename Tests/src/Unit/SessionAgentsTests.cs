namespace Markwardt.AutoSystem.Tests;

public sealed class SessionAgentsTests
{
    [Fact]
    public async Task TheAgentOfASessionIsRememberedAcrossInstancesAndCanBeForgotten()
    {
        using TempFolder folder = new();
        AutoSystemPaths paths = new() { DataDirectory = folder.File("data"), SetupDirectory = folder.File("setup"), CompositorSocket = folder.File("sock") };
        SessionAgents agents = new(paths);
        Assert.Null(await agents.Get("s1"));

        await agents.Set("s1", "agent-a");
        await agents.Set("s2", "agent-b");
        await agents.Set("s2", "agent-c");

        SessionAgents reopened = new(paths);
        Assert.Equal("agent-a", await reopened.Get("s1"));
        Assert.Equal("agent-c", await reopened.Get("s2"));

        await reopened.Set("s1", null);
        Assert.Null(await reopened.Get("s1"));
        Assert.Equal("agent-c", await reopened.Get("s2"));
    }
}
