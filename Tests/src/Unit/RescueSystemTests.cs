namespace Markwardt.AutoSystem.Tests;

public sealed class RescueSystemTests
{
    private readonly Mock<IProcessRunner> runner = new();

    [Fact]
    public async Task ProgramsGetAnInputOfTheirOwn()
    {
        DetachedRunner detached = new(runner.Object);

        await detached.Run("true", []);
        await detached.Run("cat", [], new ProcessOptions { Input = "text" });

        runner.Verify(r => r.Run("true", It.IsAny<IEnumerable<string>>(), It.Is<ProcessOptions>(o => o.Input == ""), It.IsAny<CancellationToken>()));
        runner.Verify(r => r.Run("cat", It.IsAny<IEnumerable<string>>(), It.Is<ProcessOptions>(o => o.Input == "text"), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public void OpensPagesAsTheUserOfGraphicalPrograms()
    {
        IReadOnlyList<string> arguments = [];
        runner.Setup(r => r.Run("setsid", It.IsAny<IEnumerable<string>>(), null, It.IsAny<CancellationToken>()))
            .Callback<string, IEnumerable<string>, ProcessOptions?, CancellationToken>((_, a, _, _) => arguments = [.. a]);
        Dictionary<string, string?> environment = new() { ["AUTOSYS_APPS_USER"] = "apps", ["WAYLAND_DISPLAY"] = "wayland-0", ["XDG_RUNTIME_DIR"] = "/run/auto-system", ["AUTOSYS_APPS_RUNTIME"] = "/run/user/5" };

        new PageOpener(runner.Object, environment.GetValueOrDefault).Open("https://example.test/?a=1&b=2");

        Assert.Equal(["sudo", "-n", "-u", "apps", "env", "WAYLAND_DISPLAY=/run/auto-system/wayland-0", "XDG_RUNTIME_DIR=/run/user/5", "firefox", "--new-window", "https://example.test/?a=1&b=2"], arguments.SkipWhile(a => a != "sudo"));

        new PageOpener(runner.Object, _ => null).Open("https://example.test");

        Assert.Equal(["sh", "firefox", "--new-window", "https://example.test"], arguments.TakeLast(4));
    }
}
