namespace Markwardt.AutoSystem.Tests;

public sealed class TerminalSessionsTests
{
    [Fact]
    public void ParsesAListLine()
    {
        TerminalSessionInfo? info = TerminalSessions.Parse("2|1|1700000000|work");
        Assert.NotNull(info);
        Assert.Equal("work", info.Name);
        Assert.Equal(2, info.Windows);
        Assert.True(info.Attached);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000), info.Created);
        Assert.Null(TerminalSessions.Parse("garbage"));
    }

    [Fact]
    public void AttachBuildsTheSudoCommand()
    {
        PtyCommand command = new TerminalSessions(Mock.Of<IProcessRunner>(), ["sudo", "-n"], null).Attach("one");
        Assert.Equal("sudo", command.Command);
        Assert.Equal(["-n", "tmux", "-u", "new-session", "-A", "-s", "one"], command.Arguments);
    }

    [Fact]
    public void AttachWithoutPrefixRunsTmuxDirectly()
    {
        PtyCommand command = new TerminalSessions(Mock.Of<IProcessRunner>(), [], null).Attach("one");
        Assert.Equal("tmux", command.Command);
        Assert.Equal(["-u", "new-session", "-A", "-s", "one"], command.Arguments);
    }

    [Fact]
    public async Task CreatePicksTheNextFreeName()
    {
        List<string[]> calls = [];
        Mock<IProcessRunner> runner = new();
        runner.Setup(r => r.Run("tmux", It.IsAny<IEnumerable<string>>(), null, It.IsAny<CancellationToken>()))
            .Callback<string, IEnumerable<string>, ProcessOptions?, CancellationToken>((_, args, _, _) => calls.Add([.. args]))
            .Returns<string, IEnumerable<string>, ProcessOptions?, CancellationToken>((_, args, _, _) => Task.FromResult(
                args.Contains("list-sessions") ? new ProcessResult(0, "1|0|1700000000|terminal 1\n", string.Empty) : new ProcessResult(0, string.Empty, string.Empty)));
        string name = await new TerminalSessions(runner.Object, [], null).Create();
        Assert.Equal("terminal 2", name);
        Assert.Contains(calls, c => c.SequenceEqual(["-u", "new-session", "-d", "-s", "terminal 2"]));
    }

    [Fact]
    public async Task RenameAndDeleteTargetTheExactSession()
    {
        List<string[]> calls = [];
        Mock<IProcessRunner> runner = new();
        runner.Setup(r => r.Run("tmux", It.IsAny<IEnumerable<string>>(), null, It.IsAny<CancellationToken>()))
            .Callback<string, IEnumerable<string>, ProcessOptions?, CancellationToken>((_, args, _, _) => calls.Add([.. args]))
            .ReturnsAsync(new ProcessResult(0, string.Empty, string.Empty));
        TerminalSessions sessions = new(runner.Object, [], null);
        Assert.True(await sessions.Rename("a", "b"));
        Assert.True(await sessions.Delete("b"));
        Assert.Equal(["-u", "rename-session", "-t", "=a", "b"], calls[0]);
        Assert.Equal(["-u", "kill-session", "-t", "=b"], calls[1]);
    }
}
