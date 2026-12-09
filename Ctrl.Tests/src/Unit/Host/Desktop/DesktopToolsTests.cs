namespace Markwardt.ControlScript.Tests;

public sealed class DesktopToolsTests
{
    private readonly Mock<IProcessRunner> runner = new();
    private readonly Dictionary<string, string> environment = new()
    {
        ["PATH"] = "/usr/bin:/bin",
        ["HOME"] = "/home/u",
        ["DISPLAY"] = ":7",
        ["XAUTHORITY"] = "/tmp/xauth",
        ["GITHUB_TOKEN"] = "secret",
        ["SECRET_KEY"] = "secret",
        ["LD_PRELOAD"] = "/evil.so",
        ["WAYLAND_DISPLAY"] = "wayland-1",
    };

    private ProcessSpec? spec;

    private DesktopTools Create()
    {
        runner.Setup(item => item.FindExecutable(It.IsAny<string>(), It.IsAny<string?>())).Returns<string, string?>((name, path) => name == "xdotool" && path == "/usr/bin:/bin" ? "/usr/bin/xdotool" : null);
        runner.Setup(item => item.Run(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>(), It.IsAny<CancellationToken>())).Returns<ProcessSpec, IChildProcessScope, CancellationToken>((given, _, _) =>
        {
            spec = given;
            return ValueTask.FromResult(new ProcessOutcome { ExitCode = 0, Output = "out", ErrorOutput = "err" });
        });
        return new DesktopTools(runner.Object, environment);
    }

    [Fact]
    public void HasUsesThePathOfTheRuntimeEnvironment()
    {
        DesktopTools tools = Create();
        Assert.True(tools.Has("xdotool"));
        Assert.False(tools.Has("wmctrl"));
    }

    [Fact]
    public async Task RunStartsTheToolDirectlyWithTheArguments()
    {
        await Create().Run("xdotool", ["key", "a b"]);
        Assert.Equal(["xdotool", "key", "a b"], spec!.Command);
        Assert.Equal("/", spec.WorkingDirectory);
        Assert.NotNull(spec.Timeout);
        Assert.False(spec.Detached);
    }

    [Fact]
    public async Task RunReturnsTheOutcome()
    {
        DesktopToolResult result = await Create().Run("xdotool", []);
        Assert.True(result.Success);
        Assert.Equal("out", result.Output);
        Assert.Equal("err", result.Error);
    }

    [Fact]
    public async Task OnlyTheDisplayRelatedVariablesArePassed()
    {
        await Create().Run("xdotool", []);
        Assert.Equal("/usr/bin:/bin", spec!.Environment["PATH"]);
        Assert.Equal(":7", spec.Environment["DISPLAY"]);
        Assert.Equal("/tmp/xauth", spec.Environment["XAUTHORITY"]);
        Assert.Equal("wayland-1", spec.Environment["WAYLAND_DISPLAY"]);
        Assert.DoesNotContain("GITHUB_TOKEN", spec.Environment.Keys);
        Assert.DoesNotContain("SECRET_KEY", spec.Environment.Keys);
        Assert.DoesNotContain("LD_PRELOAD", spec.Environment.Keys);
    }

    [Fact]
    public async Task ATimedOutToolReportsExitCode124()
    {
        DesktopTools tools = Create();
        runner.Setup(item => item.Run(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>(), It.IsAny<CancellationToken>())).ReturnsAsync(new ProcessOutcome { ExitCode = 137, TimedOut = true });
        DesktopToolResult result = await tools.Run("xdotool", []);
        Assert.Equal(124, result.ExitCode);
        Assert.False(result.Success);
    }

    [Fact]
    public async Task AToolThatCannotStartReportsExitCode127()
    {
        DesktopTools tools = Create();
        runner.Setup(item => item.Run(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>(), It.IsAny<CancellationToken>())).Throws(ScriptException.ProcessError("no such executable"));
        DesktopToolResult result = await tools.Run("xdotool", []);
        Assert.Equal(127, result.ExitCode);
        Assert.Contains("no such executable", result.Error);
    }

    [Fact]
    public async Task OtherErrorsPropagate()
    {
        DesktopTools tools = Create();
        runner.Setup(item => item.Run(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>(), It.IsAny<CancellationToken>())).Throws(ScriptException.PermissionError("no"));
        await Assert.ThrowsAsync<ScriptException>(async () => await tools.Run("xdotool", []));
    }

    [Fact]
    public async Task ANonZeroExitIsNotASuccess()
    {
        DesktopTools tools = Create();
        runner.Setup(item => item.Run(It.IsAny<ProcessSpec>(), It.IsAny<IChildProcessScope>(), It.IsAny<CancellationToken>())).ReturnsAsync(new ProcessOutcome { ExitCode = 3 });
        Assert.False((await tools.Run("xdotool", [])).Success);
    }
}
