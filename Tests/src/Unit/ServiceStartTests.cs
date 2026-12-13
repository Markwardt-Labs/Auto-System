namespace Markwardt.AutoSystem.Tests;

/// <summary>The start script of the service and the marks the service leaves for it.</summary>
public sealed class ServiceStartTests : IDisposable
{
    public ServiceStartTests()
    {
        Directory.CreateDirectory(State);
        Program(folder.File("auto-agent"), "new");
    }

    private readonly TempFolder folder = new();

    private string State => folder.File("state");

    private string Failures => File.Exists(Path.Combine(State, "failures")) ? File.ReadAllText(Path.Combine(State, "failures")).Trim() : "none";

    public void Dispose()
        => folder.Dispose();

    private void Program(string path, string name)
    {
        File.WriteAllText(path, $"#!/bin/sh\necho {name} $1\n");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private string Start()
    {
        ProcessStartInfo info = new("sh") { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
        info.ArgumentList.Add(Path.Combine(ChrootRoot.Repository, "Image", "rootfs", "usr", "libexec", "auto-system", "start-agent"));
        info.Environment["AUTOSYS_AGENT_STATE"] = State;
        info.Environment["AUTOSYS_AGENT_BINARY"] = folder.File("auto-agent");
        using Process process = Process.Start(info)!;
        string output = process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        return output.Trim();
    }

    [Fact]
    public void ABuildThatKeepsFailingGivesWayToTheLastOneThatWorked()
    {
        Program(Path.Combine(State, "auto-agent.good"), "good");

        Assert.Equal(["new serve", "new serve", "new serve", "good serve"], [Start(), Start(), Start(), Start()]);
        Assert.Equal("4", Failures);
    }

    [Fact]
    public void WithoutAnEarlierBuildThePresentOneKeepsBeingStarted()
        => Assert.Equal(["new serve", "new serve", "new serve", "new serve"], [Start(), Start(), Start(), Start()]);

    [Fact]
    public async Task ABuildThatRunsClearsTheCountAndIsKept()
    {
        Start();
        ServiceHealth health = new(State, folder.File("auto-agent"), TimeSpan.Zero);

        await health.Confirm();

        Assert.Equal("none", Failures);
        string good = Path.Combine(State, "auto-agent.good");
        Assert.Equal(File.ReadAllText(folder.File("auto-agent")), File.ReadAllText(good));
        Assert.True(File.GetUnixFileMode(good).HasFlag(UnixFileMode.UserExecute));

        // The copy running by itself leaves itself alone.
        await new ServiceHealth(State, good, TimeSpan.Zero).Confirm();
        Assert.False(File.Exists(good + ".part"));
    }
}
