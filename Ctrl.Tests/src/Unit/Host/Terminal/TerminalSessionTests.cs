namespace Markwardt.ControlScript.Tests;

public sealed class TerminalSessionTests : IAsyncLifetime
{
    public TerminalSessionTests()
        => session = new TerminalSession(process, new TerminalKeyEncoder(), new TerminalSnapshotBuilder(new TerminalPalette()), 20, 5);

    private readonly FakeTerminalProcess process = new();
    private readonly TerminalSession session;
    private readonly TimeSpan patience = TimeSpan.FromSeconds(5);

    public Task InitializeAsync()
        => Task.CompletedTask;

    public async Task DisposeAsync()
        => await session.DisposeAsync();

    private async Task Show(string text)
    {
        await session.Wait(TimeSpan.Zero);
        process.Emit(text);
        Assert.True(await session.Wait(patience));
    }

    private string Line(TerminalSnapshotData snapshot, int row)
        => string.Concat(snapshot.Lines[row].Runs.Select(run => run.Text));

    private async Task Until(Func<bool> condition)
    {
        DateTime end = DateTime.UtcNow + patience;
        while (!condition() && DateTime.UtcNow < end)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }

    [Fact]
    public async Task OutputOfTheProgramAppearsInTheSnapshot()
    {
        await Show("hello\r\nworld");
        TerminalSnapshotData snapshot = session.Snapshot();
        Assert.Equal("hello", Line(snapshot, 0));
        Assert.Equal("world", Line(snapshot, 1));
        Assert.Equal((20, 5), (session.Columns, session.Rows));
        Assert.True(session.IsRunning);
        Assert.Null(session.ExitCode);
    }

    [Fact]
    public async Task TheFirstWaitReturnsAtOnceAndLaterOnesNeedAChange()
    {
        Assert.True(await session.Wait(patience));
        Assert.False(await session.Wait(TimeSpan.FromMilliseconds(100)));
        process.Emit("x");
        Assert.True(await session.Wait(patience));
        Assert.False(await session.Wait(TimeSpan.FromMilliseconds(100)));
    }

    [Fact]
    public async Task ASnapshotVersionGrowsWithEveryChange()
    {
        long first = session.Snapshot().Version;
        await Show("a");
        long second = session.Snapshot().Version;
        await Show("b");
        Assert.True(second > first);
        Assert.True(session.Snapshot().Version > second);
        Assert.Equal(session.Snapshot().Version, session.Snapshot().Version);
    }

    [Fact]
    public async Task WaitSuspendsUntilOutputArrives()
    {
        await session.Wait(patience);
        Task<bool> waiting = session.Wait(patience).AsTask();
        await Task.Delay(100);
        Assert.False(waiting.IsCompleted);
        process.Emit("data");
        Assert.True(await waiting);
    }

    [Fact]
    public async Task WaitWithoutALimitEndsWhenTheProgramExits()
    {
        await session.Wait(patience);
        Task<bool> waiting = session.Wait(null).AsTask();
        process.End(0);
        Assert.False(await waiting);
    }

    [Fact]
    public async Task ChangesBeforeTheExitAreReportedBeforeFalse()
    {
        await session.Wait(patience);
        process.Emit("last words");
        process.End(0);
        await Until(() => !session.IsRunning);
        Assert.True(await session.Wait(patience));
        Assert.False(await session.Wait(patience));
        Assert.Equal("last words", Line(session.Snapshot(), 0));
    }

    [Fact]
    public async Task ExitCodeAndIsRunningFollowTheProgram()
    {
        process.Emit("bye");
        process.End(3);
        await Until(() => !session.IsRunning);
        Assert.Equal(3, session.ExitCode);
        Assert.Equal("bye", Line(session.Snapshot(), 0));
    }

    [Fact]
    public async Task WaitHonorsCancellation()
    {
        await session.Wait(patience);
        using CancellationTokenSource cancel = new(TimeSpan.FromMilliseconds(50));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await session.Wait(patience, cancel.Token));
    }

    [Fact]
    public async Task ClosingKillsTheProgramAndEndsWaits()
    {
        await session.Wait(patience);
        Task<bool> waiting = session.Wait(null).AsTask();
        await session.DisposeAsync();
        Assert.True(process.Killed);
        Assert.True(process.Disposed);
        Assert.False(session.IsRunning);
        Assert.False(await waiting);
        Assert.False(await session.Wait(patience));
        await session.DisposeAsync();
    }

    [Fact]
    public async Task WriteSendsRawBytes()
    {
        session.Write(Encoding.UTF8.GetBytes("ls\r"));
        Assert.Equal("ls\r", process.Written);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task SendKeyEncodesAndFollowsTheCursorKeyMode()
    {
        session.SendKey("Up", TerminalModifiers.None, null);
        session.SendKey("C", TerminalModifiers.Control, null);
        session.SendKey("A", TerminalModifiers.None, "a");
        Assert.Equal("\u001b[A\u0003a", process.Written);
        await Show("\e[?1h");
        session.SendKey("Up", TerminalModifiers.None, null);
        Assert.EndsWith("\u001bOA", process.Written);
        await Show("\e[?1l");
        session.SendKey("Up", TerminalModifiers.None, null);
        Assert.EndsWith("\u001b[A", process.Written);
    }

    [Fact]
    public async Task SendKeyPassesTheEncoderTheModes()
    {
        Mock<ITerminalKeyEncoder> encoder = new();
        encoder.Setup(item => item.Encode("Up", TerminalModifiers.Shift, null, true)).Returns(Encoding.UTF8.GetBytes("X"));
        FakeTerminalProcess other = new();
        await using TerminalSession custom = new(other, encoder.Object, new TerminalSnapshotBuilder(new TerminalPalette()), 10, 3);
        other.Emit("\e[?1h");
        await custom.Wait(patience);
        await Task.Delay(100);
        custom.SendKey("Up", TerminalModifiers.Shift, null);
        encoder.Verify(item => item.Encode("Up", TerminalModifiers.Shift, null, true), Times.Once);
        Assert.Equal("X", other.Written);
    }

    [Fact]
    public void InputThatCannotBeQueuedIsAnError()
    {
        process.Full = true;

        ScriptException failure = Assert.Throws<ScriptException>(() => session.Paste("text"));

        Assert.Equal("InputOutputError", failure.Error.Kind.Name);
        Assert.Throws<ScriptException>(() => session.SendKey("Enter", TerminalModifiers.None, null));
    }

    [Fact]
    public async Task PasteIsBracketedOnlyWhenTheProgramAsked()
    {
        session.Paste("a\nb\r\nc");
        Assert.Equal("a\rb\rc", process.Written);
        await Show("\e[?2004h");
        session.Paste("x\ny");
        Assert.EndsWith("\u001b[200~x\ny\u001b[201~", process.Written);
        session.Paste("evil\u001b[201~rest");
        Assert.EndsWith("\u001b[200~evilrest\u001b[201~", process.Written);
    }

    [Fact]
    public async Task ResizeChangesTheEmulatorAndTellsTheProgram()
    {
        await session.Wait(patience);
        session.Resize(30, 8);
        Assert.Equal([(30, 8)], process.Resizes);
        Assert.Equal((30, 8), (session.Columns, session.Rows));
        Assert.Equal((30, 8), (session.Snapshot().Columns, session.Snapshot().Rows));
        Assert.True(await session.Wait(patience));
        session.Resize(30, 8);
        Assert.Single(process.Resizes);
        Assert.False(await session.Wait(TimeSpan.FromMilliseconds(100)));
    }

    [Fact]
    public async Task ScrollBackMovesThroughTheHistoryAndIsClamped()
    {
        await Show(string.Join("\r\n", Enumerable.Range(1, 12).Select(number => $"line {number}")));
        TerminalSnapshotData bottom = session.Snapshot();
        Assert.Equal(["line 8", "line 9", "line 10", "line 11", "line 12"], Enumerable.Range(0, 5).Select(row => Line(bottom, row)));
        Assert.Equal(7, bottom.ScrollbackLines);
        session.ScrollBack(3);
        TerminalSnapshotData back = session.Snapshot();
        Assert.Equal(3, back.ScrollOffset);
        Assert.Equal("line 5", Line(back, 0));
        session.ScrollBack(-1);
        Assert.Equal("line 6", Line(session.Snapshot(), 0));
        session.ScrollBack(1000);
        Assert.Equal(7, session.Snapshot().ScrollOffset);
        Assert.Equal("line 1", Line(session.Snapshot(), 0));
        session.ScrollBack(-1000);
        Assert.Equal(0, session.Snapshot().ScrollOffset);
    }

    [Fact]
    public async Task ScrollingChangesCountAsAChange()
    {
        await Show(string.Join("\r\n", Enumerable.Range(1, 12).Select(number => $"line {number}")));
        session.ScrollBack(2);
        Assert.True(await session.Wait(patience));
        session.ScrollBack(-100);
        Assert.True(await session.Wait(patience));
        session.ScrollBack(-100);
        Assert.False(await session.Wait(TimeSpan.FromMilliseconds(100)));
    }

    [Fact]
    public async Task AScrolledViewStaysOnTheSameLinesWhileOutputArrives()
    {
        await Show(string.Join("\r\n", Enumerable.Range(1, 12).Select(number => $"line {number}")));
        session.ScrollBack(3);
        string before = Line(session.Snapshot(), 0);
        await Show("\r\nline 13\r\nline 14");
        TerminalSnapshotData after = session.Snapshot();
        Assert.Equal(before, Line(after, 0));
        Assert.Equal(5, after.ScrollOffset);
    }

    [Fact]
    public async Task TypingScrollsBackToTheBottom()
    {
        await Show(string.Join("\r\n", Enumerable.Range(1, 12).Select(number => $"line {number}")));
        session.ScrollBack(4);
        session.SendKey("A", TerminalModifiers.None, "a");
        Assert.Equal(0, session.Snapshot().ScrollOffset);
        session.ScrollBack(4);
        session.Paste("x");
        Assert.Equal(0, session.Snapshot().ScrollOffset);
    }

    [Fact]
    public async Task AtLeastFiveThousandLinesOfHistoryAreKept()
    {
        await Show(string.Join("\r\n", Enumerable.Range(1, 6100).Select(number => $"n{number}")));
        await Until(() => Enumerable.Range(0, session.Snapshot().Lines.Count).Any(row => Line(session.Snapshot(), row) == "n6100"));
        TerminalSnapshotData snapshot = session.Snapshot();
        Assert.Equal(5000, snapshot.ScrollbackLines);
        session.ScrollBack(100000);
        Assert.Equal("n1096", Line(session.Snapshot(), 0));
    }

    [Fact]
    public async Task TheAlternateScreenHasNoHistory()
    {
        await Show(string.Join("\r\n", Enumerable.Range(1, 12).Select(number => $"line {number}")));
        await Show("\e[?1049h\e[Hfull screen");
        TerminalSnapshotData snapshot = session.Snapshot();
        Assert.Equal(0, snapshot.ScrollbackLines);
        Assert.Equal("full screen", Line(snapshot, 0));
        session.ScrollBack(5);
        Assert.Equal(0, session.Snapshot().ScrollOffset);
        await Show("\e[?1049l");
        Assert.Equal("line 12", Line(session.Snapshot(), 4));
    }

    [Fact]
    public async Task TheTitleFollowsTheProgram()
    {
        await Show("\e]2;build\a");
        Assert.Equal("build", session.Title);
        Assert.Equal("build", session.Snapshot().Title);
    }

    [Fact]
    public async Task QueriesOfTheProgramAreAnswered()
    {
        await Show("ab\e[6n");
        await Until(() => process.Written.Length > 0);
        Assert.Equal("\u001b[1;3R", process.Written);
    }

    [Fact]
    public async Task WritingAfterTheProgramEndedIsIgnored()
    {
        process.End(0);
        await Until(() => !session.IsRunning);
        session.Write(Encoding.UTF8.GetBytes("x"));
        session.SendKey("Enter", TerminalModifiers.None, null);
        session.Paste("p");
        Assert.False(session.IsRunning);
    }
}
