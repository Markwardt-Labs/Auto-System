namespace Markwardt.ControlScript.Tests;

public sealed class DaemonLauncherTests
{
    public DaemonLauncherTests()
    {
        starter.Setup(item => item.Start(It.IsAny<ProcessStartInfo>())).Callback<ProcessStartInfo>(info => seen = info).Returns(() => Process.Start(new ProcessStartInfo("/bin/true") { RedirectStandardInput = true }));
    }

    private readonly FakeEnvironment environment = new("/work", true);
    private readonly Mock<IProcessStarter> starter = new();
    private ProcessStartInfo? seen;

    private string[] Arguments()
    {
        string[] all = [.. seen!.ArgumentList];
        int index = Array.IndexOf(all, "daemon");
        return all[index..];
    }

    [Fact]
    public void LaunchesTheDaemonInForegroundModeWithTheRuntimeName()
    {
        new DaemonLauncher(environment, starter.Object).Launch("agent", new RuntimeStart());

        Assert.Equal(["daemon", "--foreground", "--runtime", "agent"], Arguments());
    }

    [Fact]
    public void PassesHeadlessAndAllow()
    {
        new DaemonLauncher(environment, starter.Object).Launch("agent", new RuntimeStart { Headless = true, Allow = ["Shell", "Network"] });

        Assert.Equal(["daemon", "--foreground", "--runtime", "agent", "--headless", "--allow", "Shell", "--allow", "Network"], Arguments());
    }

    [Fact]
    public void DetachesWithSetsidWhenItExists()
    {
        new DaemonLauncher(environment, starter.Object).Launch("agent", new RuntimeStart());

        if (File.Exists("/usr/bin/setsid"))
        {
            Assert.Equal("/usr/bin/setsid", seen!.FileName);
            Assert.Equal("--fork", seen.ArgumentList[0]);
        }
        else
        {
            Assert.NotEqual("/usr/bin/setsid", seen!.FileName);
        }
    }

    [Fact]
    public void RedirectsAllStandardStreamsSoTheDaemonDoesNotHoldTheTerminal()
    {
        new DaemonLauncher(environment, starter.Object).Launch("agent", new RuntimeStart());

        Assert.True(seen!.RedirectStandardInput);
        Assert.True(seen.RedirectStandardOutput);
        Assert.True(seen.RedirectStandardError);
        Assert.False(seen.UseShellExecute);
    }

    [Fact]
    public void TheDaemonStartsWithAReducedEnvironment()
    {
        environment.Variables["HOME"] = "/home/u";
        environment.Variables["PATH"] = "/usr/bin";
        environment.Variables["DISPLAY"] = ":0";
        environment.Variables["AUTOSYS_APPS_USER"] = "apps";
        environment.Variables["XDG_RUNTIME_DIR"] = "/run/user/1";
        environment.Variables["AWS_SECRET_ACCESS_KEY"] = "secret";
        environment.Variables["GITHUB_TOKEN"] = "token";
        environment.Variables["SSH_AUTH_SOCK"] = "/agent";

        new DaemonLauncher(environment, starter.Object).Launch("agent", new RuntimeStart());

        Assert.Equal("/home/u", seen!.Environment["HOME"]);
        Assert.Equal("/usr/bin", seen.Environment["PATH"]);
        Assert.Equal(":0", seen.Environment["DISPLAY"]);
        Assert.Equal("apps", seen.Environment["AUTOSYS_APPS_USER"]);
        Assert.Equal("/run/user/1", seen.Environment["XDG_RUNTIME_DIR"]);
        Assert.False(seen.Environment.ContainsKey("AWS_SECRET_ACCESS_KEY"));
        Assert.False(seen.Environment.ContainsKey("GITHUB_TOKEN"));
        Assert.False(seen.Environment.ContainsKey("SSH_AUTH_SOCK"));
    }

    [Fact]
    public void UnsetVariablesAreNotPassed()
    {
        new DaemonLauncher(environment, starter.Object).Launch("agent", new RuntimeStart());

        Assert.DoesNotContain("HOME", seen!.Environment.Keys);
    }

    [Fact]
    public void AStarterThatReturnsNullIsUnreachable()
    {
        starter.Setup(item => item.Start(It.IsAny<ProcessStartInfo>())).Returns((Process?)null);

        Assert.Throws<RuntimeUnreachableException>(() => new DaemonLauncher(environment, starter.Object).Launch("agent", new RuntimeStart()));
    }

    [Fact]
    public void AStartFailureIsUnreachable()
    {
        starter.Setup(item => item.Start(It.IsAny<ProcessStartInfo>())).Throws(new System.ComponentModel.Win32Exception("no such file"));

        RuntimeUnreachableException failure = Assert.Throws<RuntimeUnreachableException>(() => new DaemonLauncher(environment, starter.Object).Launch("agent", new RuntimeStart()));

        Assert.Contains("no such file", failure.Message);
    }
}
