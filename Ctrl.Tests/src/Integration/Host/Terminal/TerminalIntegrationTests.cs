namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class TerminalIntegrationTests : IDisposable
{
    public TerminalIntegrationTests()
        => context = fixture.Context();

    private readonly HostFixture fixture = new();
    private readonly IInstanceContext context;
    private readonly TimeSpan patience = TimeSpan.FromSeconds(20);

    public void Dispose()
    {
        context.Stop().AsTask().GetAwaiter().GetResult();
        fixture.Dispose();
    }

    private async Task<TerminalSessionValue> Open(string[] command, params (string Name, ScriptValue Value)[] options)
        => (TerminalSessionValue)await fixture.Call(context, "Terminal", "Open", fixture.Named([V.Strings(command)], options));

    private string[] Text(TerminalSessionValue handle)
        => [.. handle.Session.Snapshot().Lines.Select(Line)];

    private string Line(TerminalLineData line)
    {
        StringBuilder text = new();
        foreach (TerminalRunData run in line.Runs)
        {
            text.Append(' ', Math.Max(0, run.Column - text.Length)).Append(run.Text);
        }

        return text.ToString();
    }

    private async Task<string[]> UntilScreen(TerminalSessionValue handle, Func<string[], bool> condition)
    {
        DateTime end = DateTime.UtcNow + patience;
        string[] lines = Text(handle);
        while (!condition(lines) && DateTime.UtcNow < end)
        {
            await handle.Session.Wait(TimeSpan.FromMilliseconds(200));
            lines = Text(handle);
        }

        Assert.True(condition(lines), $"The screen was:\n{string.Join('\n', lines)}");
        return lines;
    }

    [PtyFact]
    public async Task PastingToAProgramThatDoesNotReadHoldsNothingUp()
    {
        TerminalSessionValue handle = await Open(["sleep", "30"]);
        string text = new('x', 150 * 1024);

        await Task.Run(() =>
        {
            handle.Session.Paste(text);
            handle.Session.Resize(100, 30);
            handle.Session.SendKey("Enter", TerminalModifiers.None, null);
        }).WaitAsync(TimeSpan.FromSeconds(10));
        await handle.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));
    }

    [PtyFact]
    public async Task AQueuedPasteReachesTheProgramWhole()
    {
        TerminalSessionValue handle = await Open(["/bin/sh", "-c", "stty raw -echo; echo ready; head -c 300000 | wc -c; sleep 30"]);
        await UntilScreen(handle, lines => lines.Any(line => line.Contains("ready", StringComparison.Ordinal)));

        handle.Session.Paste(new string('x', 300000));

        await UntilScreen(handle, lines => lines.Any(line => line.Contains("300000", StringComparison.Ordinal)));
    }

    private async Task Type(TerminalSessionValue handle, string text)
    {
        foreach (char character in text)
        {
            handle.Session.SendKey(null, TerminalModifiers.None, character.ToString());
        }

        handle.Session.SendKey("Enter", TerminalModifiers.None, null);
        await Task.CompletedTask;
    }

    private async Task<bool> BecomesDead(int processId)
    {
        DateTime end = DateTime.UtcNow + patience;
        while (DateTime.UtcNow < end)
        {
            try
            {
                if (File.ReadAllText($"/proc/{processId}/stat").Contains(") Z", StringComparison.Ordinal))
                {
                    return true;
                }
            }
            catch (IOException)
            {
                return true;
            }

            await Task.Delay(25);
        }

        return false;
    }

    [PtyFact]
    public async Task ACommandThatEchoesShowsItsOutputAndExitCode()
    {
        TerminalSessionValue handle = await Open(["/bin/sh", "-c", "echo hello"]);
        string[] lines = await UntilScreen(handle, screen => screen[0] == "hello");
        Assert.Equal("hello", lines[0]);
        DateTime end = DateTime.UtcNow + patience;
        while (handle.Session.IsRunning && DateTime.UtcNow < end)
        {
            await handle.Session.Wait(TimeSpan.FromMilliseconds(100));
        }

        Assert.False(handle.Session.IsRunning);
        Assert.Equal(0, handle.Session.ExitCode);
        Assert.False(await handle.Session.Wait(TimeSpan.FromSeconds(1)) && handle.Session.IsRunning);
    }

    [PtyFact]
    public async Task ANonZeroExitCodeIsReported()
    {
        TerminalSessionValue handle = await Open(["/bin/sh", "-c", "exit 7"]);
        DateTime end = DateTime.UtcNow + patience;
        while (handle.Session.IsRunning && DateTime.UtcNow < end)
        {
            await handle.Session.Wait(TimeSpan.FromMilliseconds(100));
        }

        Assert.Equal(7, handle.Session.ExitCode);
    }

    [PtyFact]
    public async Task AnInteractiveShellEchoesWhatIsTyped()
    {
        TerminalSessionValue handle = await Open(["/bin/sh"], ("environment", V.M(("PS1", V.S("$ ")))));
        await UntilScreen(handle, screen => screen[0].StartsWith('$'));
        await Type(handle, "echo hi");
        string[] lines = await UntilScreen(handle, screen => screen.Contains("hi"));
        Assert.Contains("$ echo hi", lines);
        Assert.Contains("hi", lines);
        handle.Session.SendKey("D", TerminalModifiers.Control, null);
        DateTime end = DateTime.UtcNow + patience;
        while (handle.Session.IsRunning && DateTime.UtcNow < end)
        {
            await handle.Session.Wait(TimeSpan.FromMilliseconds(100));
        }

        Assert.Equal(0, handle.Session.ExitCode);
    }

    [PtyFact]
    public async Task TheChildSeesTheTerminalEnvironmentAndSize()
    {
        TerminalSessionValue handle = await Open(["/bin/sh", "-c", "echo \"$TERM $COLORTERM $EXTRA\"; stty size; sleep 0.2"], ("columns", V.I(100)), ("rows", V.I(30)), ("environment", V.M(("EXTRA", V.S("yes")))));
        string[] lines = await UntilScreen(handle, screen => screen.Contains("30 100"));
        Assert.Contains("xterm-256color truecolor yes", lines);
    }

    [PtyFact]
    public async Task ResizingChangesTheSizeTheProgramSees()
    {
        TerminalSessionValue handle = await Open(["/bin/sh"], ("environment", V.M(("PS1", V.S("$ ")))));
        await UntilScreen(handle, screen => screen[0].StartsWith('$'));
        handle.Session.Resize(60, 10);
        await Type(handle, "stty size");
        await UntilScreen(handle, screen => screen.Contains("10 60"));
        Assert.Equal((60, 10), (handle.Session.Snapshot().Columns, handle.Session.Snapshot().Rows));
    }

    [PtyFact]
    public async Task ColorsFromTheProgramReachTheSnapshot()
    {
        TerminalSessionValue handle = await Open(["/bin/sh", "-c", "printf '\\033[31mred\\033[0m plain\\n'; sleep 0.2"]);
        await UntilScreen(handle, screen => screen[0].Contains("plain"));
        IReadOnlyList<TerminalRunData> runs = handle.Session.Snapshot().Lines[0].Runs;
        Assert.Equal("red", runs[0].Text);
        Assert.Equal(new TerminalRgb(0xcd, 0x31, 0x31), runs[0].Foreground);
        Assert.Equal(("plain", 4), (runs[1].Text, runs[1].Column));
    }

    [PtyFact]
    public async Task ClosingKillsTheProgram()
    {
        string marker = Path.Combine(fixture.Work, "pid");
        TerminalSessionValue handle = await Open(["/bin/sh", "-c", $"echo $$ > '{marker}'; sleep 100"]);
        DateTime end = DateTime.UtcNow + patience;
        while ((!File.Exists(marker) || new FileInfo(marker).Length == 0) && DateTime.UtcNow < end)
        {
            await Task.Delay(25);
        }

        int processId = int.Parse((await File.ReadAllTextAsync(marker)).Trim(), CultureInfo.InvariantCulture);
        await handle.DisposeAsync();
        Assert.True(await BecomesDead(processId));
        Assert.False(handle.Session.IsRunning);
    }

    [PtyFact]
    public async Task StoppingTheInstanceKillsTheProgram()
    {
        string marker = Path.Combine(fixture.Work, "pid2");
        TerminalSessionValue handle = await Open(["/bin/sh", "-c", $"echo $$ > '{marker}'; sleep 100"]);
        DateTime end = DateTime.UtcNow + patience;
        while ((!File.Exists(marker) || new FileInfo(marker).Length == 0) && DateTime.UtcNow < end)
        {
            await Task.Delay(25);
        }

        int processId = int.Parse((await File.ReadAllTextAsync(marker)).Trim(), CultureInfo.InvariantCulture);
        await context.Stop();
        Assert.True(await BecomesDead(processId));
        Assert.False(handle.Session.IsRunning);
    }

    [PtyFact]
    public async Task ControlKeysReachTheProgramAsTheirControlCodes()
    {
        TerminalSessionValue handle = await Open(["/bin/sh", "-c", "stty raw -echo; head -c 2 | od -An -tx1; sleep 0.2"]);
        await Task.Delay(300);
        handle.Session.SendKey("C", TerminalModifiers.Control, null);
        handle.Session.SendKey("Up", TerminalModifiers.None, null);
        await UntilScreen(handle, screen => screen.Any(line => line.Contains("03 1b", StringComparison.Ordinal)));
    }

    [PtyFact]
    public async Task AMissingProgramIsAProcessError()
        => await V.ThrowsTask("ProcessError", async () => await fixture.Call(context, "Terminal", "Open", V.Strings("definitely-not-a-program-xyz")));

    [PtyFact]
    public async Task AnIsolatedInstanceOpensNoTerminal()
    {
        IInstanceContext isolated = fixture.Context(name: "isolated", isolated: true);
        await V.ThrowsTask("PermissionError", async () => await fixture.Call(isolated, "Terminal", "Open", V.Strings("/bin/sh")));
    }
}
