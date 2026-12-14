namespace Markwardt.AutoSystem.Tests;

public sealed class ProcessRunnerTests
{
    [Fact]
    public async Task CapturesOutputExitCodeAndLines()
    {
        List<string> lines = [];
        ProcessResult result = await new ProcessRunner().Run("sh", ["-c", "echo out; echo err 1>&2; exit 3"], new ProcessOptions { OnLine = lines.Add });
        Assert.Equal(3, result.ExitCode);
        Assert.Equal("out", result.Output.Trim());
        Assert.Equal("err", result.Error.Trim());
        Assert.Contains("out", lines);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task PassesInputAndEnvironment()
    {
        ProcessResult result = await new ProcessRunner().Run(
            "sh",
            ["-c", "read x; echo \"$x:$AUTOSYS_TEST_VALUE\""],
            new ProcessOptions { Input = "hello\n", Environment = new Dictionary<string, string?> { ["AUTOSYS_TEST_VALUE"] = "v" } });
        Assert.Equal("hello:v", result.Output.Trim());
    }

    [Fact]
    public async Task AMissingProgramIsAFailureNotACrash()
    {
        ProcessResult result = await new ProcessRunner().Run("definitely-not-a-program", []);
        Assert.Equal(127, result.ExitCode);
    }

    [Fact]
    public async Task CancellationKillsTheProcess()
    {
        using CancellationTokenSource source = new(TimeSpan.FromMilliseconds(200));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ProcessRunner().Run("sleep", ["30"], null, source.Token));
    }

    [Fact]
    public async Task AProgramThatDoesNotReadItsInputCanBeCancelled()
    {
        using CancellationTokenSource source = new(TimeSpan.FromMilliseconds(300));
        ProcessOptions options = new() { Input = new string('x', 4_000_000) };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ProcessRunner().Run("sleep", ["30"], options, source.Token).WaitAsync(TimeSpan.FromSeconds(20)));
    }

    [Fact]
    public async Task AProgramThatEndsWithoutReadingItsInputIsNotAFailure()
    {
        ProcessResult result = await new ProcessRunner().Run("true", [], new ProcessOptions { Input = new string('x', 4_000_000) });

        Assert.True(result.Succeeded);
    }
}
