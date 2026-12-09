namespace Markwardt.ControlScript.Tests;

internal sealed class VirtualX11 : IDisposable
{
    private readonly TemporaryFolder folder = new();
    private readonly List<Process> processes = [];
    private readonly Process? server;

    public VirtualX11()
    {
        string? xvfb = PrivateDbusDaemon.Locate("Xvfb");
        if (xvfb is null)
        {
            return;
        }

        ProcessStartInfo info = new(xvfb) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (string argument in new[] { "-displayfd", "1", "-screen", "0", "1024x768x24", "-nolisten", "tcp" })
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment.Remove("DISPLAY");
        Process started = Process.Start(info)!;
        started.ErrorDataReceived += (_, _) => { };
        started.BeginErrorReadLine();
        string? number = started.StandardOutput.ReadLine();
        if (string.IsNullOrWhiteSpace(number))
        {
            started.Kill(true);
            started.Dispose();
            return;
        }

        server = started;
        Display = ":" + number.Trim();
    }

    public bool IsAvailable => server is not null;

    public string Display { get; } = string.Empty;

    public Dictionary<string, string> Environment()
        => new()
        {
            ["PATH"] = System.Environment.GetEnvironmentVariable("PATH") ?? "/usr/bin:/bin",
            ["HOME"] = folder.Path,
            ["DISPLAY"] = Display,
            ["XDG_RUNTIME_DIR"] = folder.Path,
            ["XDG_SESSION_TYPE"] = "x11",
            ["LANG"] = "C",
        };

    public DesktopTools Tools()
        => new(new ProcessRunner(new SignalSender()), Environment());

    public Process Spawn(string program, params string[] arguments)
    {
        ProcessStartInfo info = new(PrivateDbusDaemon.Locate(program) ?? program) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment.Clear();
        foreach (KeyValuePair<string, string> pair in Environment())
        {
            info.Environment[pair.Key] = pair.Value;
        }

        Process process = Process.Start(info)!;
        process.OutputDataReceived += (_, _) => { };
        process.ErrorDataReceived += (_, _) => { };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        processes.Add(process);
        return process;
    }

    public async Task<bool> StartWindowManager()
    {
        Spawn("openbox", "--sm-disable");
        DesktopTools tools = Tools();
        for (int attempt = 0; attempt < 300; attempt++)
        {
            DesktopToolResult result = await tools.Run("xprop", ["-root", "_NET_SUPPORTING_WM_CHECK"]);
            if (result.Success && result.Output.Contains("window id", StringComparison.Ordinal))
            {
                return true;
            }

            await Task.Delay(100);
        }

        return false;
    }

    public async Task<bool> SpawnPlainWindow()
    {
        Spawn("xmessage", "-title", "Plain Window", "-geometry", "100x100+0+0", "plain");
        DesktopTools tools = Tools();
        for (int attempt = 0; attempt < 300; attempt++)
        {
            DesktopToolResult result = await tools.Run("xdotool", ["search", "--name", "Plain Window"]);
            if (result.Success && result.Output.Trim().Length > 0)
            {
                return true;
            }

            await Task.Delay(100);
        }

        return false;
    }

    public async Task<bool> WaitForWindow(string title)
    {
        DesktopTools tools = Tools();
        for (int attempt = 0; attempt < 300; attempt++)
        {
            DesktopToolResult result = await tools.Run("wmctrl", ["-l"]);
            if (result.Success && result.Output.Contains(title, StringComparison.Ordinal))
            {
                return true;
            }

            await Task.Delay(100);
        }

        return false;
    }

    public void Dispose()
    {
        foreach (Process process in processes)
        {
            Stop(process);
        }

        if (server is not null)
        {
            Stop(server);
        }

        folder.Dispose();
    }

    private void Stop(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(true);
                process.WaitForExit(5000);
            }
        }
        catch (InvalidOperationException)
        {
        }

        process.Dispose();
    }
}
