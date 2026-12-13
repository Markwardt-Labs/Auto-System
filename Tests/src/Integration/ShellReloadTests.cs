namespace Markwardt.AutoSystem.Tests;

/// <summary>Changes the scripts of the real shell while it runs under the headless compositor, the way the agent is told to.</summary>
[Trait("Category", "Slow")]
public sealed class ShellReloadTests
{
    private static readonly string Scripts = "/run/autosys/system";

    private static string? FindCtrl()
    {
        string root = Path.Combine(ChrootRoot.Repository, "Ctrl", "bin");
        return !Directory.Exists(root) ? null : Directory.GetFiles(root, "ctrl", SearchOption.AllDirectories)
            .Where(path => File.Exists(Path.Combine(Path.GetDirectoryName(path)!, "libhostpolicy.so")))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    // Trust needs folders and files that nobody else can write, whatever the umask here is.
    private static void Protect(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
            File.SetUnixFileMode(path, Directory.Exists(path) ? mode | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute : mode);
        }
    }

    private static string Install(CompositorHarness harness)
    {
        string source = Path.Combine(ChrootRoot.Repository, "System");
        string target = Path.Combine(harness.RunDirectory, "system");
        foreach (string directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories).Prepend(source))
        {
            string copy = Path.Combine(target, Path.GetRelativePath(source, directory));
            Directory.CreateDirectory(copy);
            Protect(copy);
            foreach (string file in Directory.GetFiles(directory))
            {
                string destination = Path.Combine(copy, Path.GetFileName(file));
                File.Copy(file, destination);
                Protect(destination);
            }
        }

        // The trusted folder and permission ceiling that the image writes for the agent's account.
        string line = File.ReadLines(Path.Combine(ChrootRoot.Repository, "Scripts", "Image.cs")).Single(text => text.Contains("trustedDirs", StringComparison.Ordinal));
        string literal = line[line.IndexOf("\"{", StringComparison.Ordinal)..(line.LastIndexOf("\");", StringComparison.Ordinal) + 1)];
        JsonNode configuration = JsonNode.Parse(JsonSerializer.Deserialize<string>(literal)!)!;
        configuration["trustedDirs"]![0]!["path"] = Scripts;
        string folder = Path.Combine(harness.RunDirectory, "home", ".config", "ctrl");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "config.json"), configuration.ToJsonString());
        Protect(folder);
        Protect(Path.Combine(folder, "config.json"));

        string data = Path.Combine(harness.RunDirectory, "data");
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(data, "setup-state.json"), "{\"complete\":true}");
        File.WriteAllText(Path.Combine(data, "tour-seen"), string.Empty);
        return target;
    }

    private static void Edit(string file, string old, string replacement)
    {
        string text = File.ReadAllText(file);
        Assert.Contains(old, text);
        File.WriteAllText(file, text.Replace(old, replacement, StringComparison.Ordinal));
    }

    private static async Task Until(CompositorHarness harness, Func<Task<bool>> condition, string what)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(30);
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < deadline, $"Timed out waiting for {what}. Log:\n{harness.Log}");
            await Task.Delay(250);
        }
    }

    // A point of the page area of the control screen that no text covers.
    private static async Task<string> Background(CompositorHarness harness)
    {
        try
        {
            await harness.Client.Screenshot("/run/autosys/shell.png");
        }
        catch (CompositorException)
        {
            // There is no frame to take yet.
            return string.Empty;
        }

        return PngImage.Load(Path.Combine(harness.RunDirectory, "shell.png")).Pixel(900, 200);
    }

    [CompositorFact]
    public async Task ChangesToTheRunningShellTakeEffectAndLeaveItWorking()
    {
        string? ctrl = FindCtrl();
        Assert.True(ctrl is not null, "The ctrl binary is not built under Ctrl/bin.");
        CompositorHarness harness = new();
        await using (harness)
        {
            string system = Install(harness);
            string command = $"env SDL_VIDEODRIVER=wayland /work/{Path.GetRelativePath(ChrootRoot.Repository, ctrl)} {Scripts}/Shell.ctrl";
            await harness.Start("1280x720", shell: command);
            await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
            await harness.Client.SetMode(DesktopMode.Control);
            await Until(harness, async () => await Background(harness) == "1E1E1E", "the shell to draw");

            Edit(Path.Combine(system, "Pages", "Overview.ctrl"), "  Memory: Text\n", "  Memory: Text\n  Note: Text = \"\"\n");
            Edit(Path.Combine(system, "Lib", "Theme.ctrl"), "Background: #1E1E1E", "Background: #123A2A");
            await Until(harness, async () => await Background(harness) == "123A2A", "the changed theme");

            // A new window makes the service that started with the old code read the windows again.
            harness.StartClient("--app-id", "test.reload", "--title", "Reload", "--color", "3366cc");
            WindowInfo client = await harness.WaitForWindow(window => window.AppId == "test.reload");
            await harness.Client.Close(client.Id);
            await harness.Client.SetMode(DesktopMode.Control);
            await Task.Delay(2000);
            Assert.Equal("123A2A", await Background(harness));
            Assert.Contains("Reloaded Shell.ctrl", harness.Log);
            Assert.DoesNotContain("was reset", harness.Log);
            Assert.False(harness.Log.Contains("TypeError", StringComparison.Ordinal), harness.Log);

            // A new permission is for the user to approve, in a window that shows what is asked and its buttons.
            Edit(Path.Combine(system, "Shell.ctrl"), "    Permission.ReadProcesses]", "    Permission.ReadProcesses,\n    Permission.Network]");
            WindowInfo approval = await harness.WaitForWindow(window => window.Title == "ctrl: approval", 30);
            Assert.InRange(approval.Width, 720, 1280);
            Assert.InRange(approval.Height, 500, 720);
            await harness.Client.Close(approval.Id);
            await Until(harness, () => Task.FromResult(harness.Log.Contains("approval was declined", StringComparison.Ordinal)), "the refusal");
            Assert.False(harness.Log.Contains("TypeError", StringComparison.Ordinal), harness.Log);
        }
    }
}
