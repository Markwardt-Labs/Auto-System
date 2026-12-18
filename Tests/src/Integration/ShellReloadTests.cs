namespace Markwardt.AutoSystem.Tests;

/// <summary>Changes the scripts of the real shell while it runs under the headless compositor, the way the agent is told to.</summary>
[Trait("Category", "Slow")]
public sealed class ShellReloadTests
{
    private static readonly string scripts = "/run/autosys/system";

    private static string? FindCtrl()
    {
        string root = Path.Combine(ChrootRoot.Repository, "Ctrl", "bin");
        return !Directory.Exists(root) ? null : Directory.GetFiles(root, "ctrl", SearchOption.AllDirectories)
            .Where(path => File.Exists(Path.Combine(Path.GetDirectoryName(path)!, "libhostpolicy.so")))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    private static string Install(CompositorHarness harness)
    {
        string source = Path.Combine(ChrootRoot.Repository, "System");
        string target = Path.Combine(harness.RunDirectory, "system");
        foreach (string directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories).Prepend(source))
        {
            string copy = Path.Combine(target, Path.GetRelativePath(source, directory));
            Directory.CreateDirectory(copy);
            foreach (string file in Directory.GetFiles(directory))
            {
                File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
            }
        }

        string data = Path.Combine(harness.RunDirectory, "data");
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(data, "setup-state.json"), "{\"complete\":true}");
        File.WriteAllText(Path.Combine(data, "tour-seen"), string.Empty);
        return target;
    }

    private static int Reloads(CompositorHarness harness)
        => harness.Log.Split("Reloaded Shell.ctrl").Length - 1;

    // The windows of a reload are rebuilt, so only what is shown is compared, not the identifiers.
    private static async Task<string> Windows(CompositorHarness harness)
        => string.Join(";", (await harness.Client.ListWindows()).Select(window => $"{window.AppId} {window.Title} {window.Width}x{window.Height}").Order(StringComparer.Ordinal));

    private static async Task AnswerOnce(TcpListener server, string body)
    {
        using TcpClient client = await server.AcceptTcpClientAsync();
        await using NetworkStream stream = client.GetStream();
        using StreamReader reader = new(stream, Encoding.ASCII, leaveOpen: true);
        while (!string.IsNullOrEmpty(await reader.ReadLineAsync()))
        {
        }

        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}"));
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
            string command = $"env SDL_VIDEODRIVER=wayland /work/{Path.GetRelativePath(ChrootRoot.Repository, ctrl)} {scripts}/Shell.ctrl";
            await harness.Start("1280x720", shell: command);
            await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
            await harness.Client.SetMode(DesktopMode.Control);
            await Until(harness, async () => await Background(harness) == "1E1E1E", "the shell to draw");

            // The watchers of the reload start a little after the first frame, and an edit before that is never seen.
            await Task.Delay(4000);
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

            // A host call the shell never made before applies at once: nothing is asked and no window opens.
            using TcpListener server = new(IPAddress.Loopback, 0);
            server.Start();
            int port = ((IPEndPoint)server.LocalEndpoint).Port;
            Task answering = AnswerOnce(server, "answered by the test");
            string windows = await Windows(harness);
            int reloads = Reloads(harness);
            File.AppendAllText(Path.Combine(system, "Shell.ctrl"), $"\nservice ReloadProbe\n  constant response = Http.Get(\"http://127.0.0.1:{port}/\")\n  Log.Warning(\"The probe was \" + response.Text)\n");
            await Until(harness, () => Task.FromResult(harness.Log.Contains("The probe was answered by the test", StringComparison.Ordinal)), "the new host call");
            await answering;
            await Until(harness, () => Task.FromResult(Reloads(harness) > reloads), "the reload to finish");
            await Task.Delay(2000);
            Assert.Equal(windows, await Windows(harness));
            Assert.False(harness.Log.Contains("TypeError", StringComparison.Ordinal), harness.Log);
        }
    }
}
