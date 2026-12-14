namespace Markwardt.AutoSystem.Tests;

/// <summary>Runs the real compositor headless inside the build root and talks to it over its control socket.</summary>
public sealed class CompositorHarness : IAsyncDisposable
{
    private static void Kill(System.Diagnostics.Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException)
        {
        }
    }

    private static void SudoRemove(string path)
    {
        try
        {
            System.Diagnostics.Process.Start("sudo", ["-n", "rm", "-rf", path])?.WaitForExit();
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }
    }

    private readonly List<System.Diagnostics.Process> children = [];
    private readonly string runDirectory = Path.Combine(Path.GetTempPath(), "autosys-run-" + Guid.NewGuid().ToString("N"));
    private System.Diagnostics.Process? compositor;
    private readonly StringBuilder log = new();

    /// <summary>Gets the control client.</summary>
    public CompositorClient Client { get; } = new();

    /// <summary>Gets the Wayland display name test clients connect to.</summary>
    public string Display { get; private set; } = string.Empty;

    /// <summary>Gets what the compositor and the shell it started have written to standard error so far.</summary>
    public string Log
    {
        get
        {
            lock (log)
            {
                return log.ToString();
            }
        }
    }

    /// <summary>Gets the folder shared with the build root, where screenshots and thumbnails are written.</summary>
    public string RunDirectory => runDirectory;

    /// <summary>Starts the compositor.</summary>
    /// <param name="outputs">The headless outputs, such as 1280x720,1024x768.</param>
    /// <param name="config">The configuration text.</param>
    /// <param name="shell">The shell command the compositor starts, if any.</param>
    /// <param name="xwayland">Whether XWayland is enabled.</param>
    public async Task Start(string outputs, string config = "", string? shell = null, bool xwayland = false)
    {
        Directory.CreateDirectory(runDirectory);
        Directory.CreateDirectory(Path.Combine(runDirectory, "home"));
        // Another build of the compositor, such as one with sanitizers, as a path inside the build root.
        string binary = Environment.GetEnvironmentVariable("AUTOSYS_TEST_COMPOSITOR") ?? "/work/.build/cbuild/auto-system-compositor";
        File.WriteAllText(Path.Combine(runDirectory, "compositor.conf"), $"xwayland = {(xwayland ? "true" : "false")}\n{config}\n");
        List<string> arguments = ["--user", ChrootRoot.UserSpec, "env", "XDG_RUNTIME_DIR=/run/autosys", "WLR_RENDERER=pixman",
            "AUTOSYS_IPC_SOCKET=/run/autosys/auto-system.sock", "AUTOSYS_THUMB_DIR=/run/autosys/thumbs", "AUTOSYS_DATA=/run/autosys/data",
            "AUTOSYS_TERMINAL_SUDO=0", "AUTOSYS_SETUP=/run/autosys/setup", "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1",
            binary, "--headless-outputs", outputs, "--config", "/run/autosys/compositor.conf"];
        if (shell is not null)
        {
            arguments.AddRange(["--shell", shell]);
        }

        compositor = Launch(arguments);
        // Read as it is written: a full pipe would stop the shell.
        compositor.ErrorDataReceived += (_, line) =>
        {
            lock (log)
            {
                log.AppendLine(line.Data);
            }
        };
        compositor.BeginErrorReadLine();
        string? ready = null;
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(30));
        while (ready is null)
        {
            string? line = await compositor.StandardOutput.ReadLineAsync(timeout.Token) ?? throw new InvalidOperationException("The compositor exited before it was ready.");
            if (line.StartsWith("READY ", StringComparison.Ordinal))
            {
                ready = line;
            }
        }

        Display = ready.Split(' ')[1];
        _ = compositor.StandardOutput.ReadToEndAsync();
        await Client.Connect(Path.Combine(runDirectory, "auto-system.sock"));
    }

    /// <summary>Makes sure the build root knows a user, which the compositor needs to allow it to use X11.</summary>
    /// <param name="userSpec">The numeric user and group, such as 1001:1001.</param>
    public void PrepareUser(string userSpec)
    {
        Directory.CreateDirectory(runDirectory);
        Launch(["--user", userSpec, "true"]).WaitForExit();
    }

    /// <summary>Starts the test client in the build root as the same user.</summary>
    /// <param name="arguments">The test client's arguments.</param>
    public System.Diagnostics.Process StartClient(params string[] arguments)
    {
        List<string> all = ["--user", ChrootRoot.UserSpec, "env", "XDG_RUNTIME_DIR=/run/autosys", $"WAYLAND_DISPLAY={Display}", "/work/.build/cbuild/autosys-test-client", .. arguments];
        System.Diagnostics.Process process = Launch(all);
        children.Add(process);
        return process;
    }

    /// <summary>Starts any program in the build root as the same user, with the display set.</summary>
    /// <param name="xDisplay">The X11 display, or null.</param>
    /// <param name="command">The program and arguments.</param>
    public System.Diagnostics.Process StartProgram(string? xDisplay, params string[] command)
    {
        List<string> all = ["--user", ChrootRoot.UserSpec, "env", "XDG_RUNTIME_DIR=/run/autosys", $"WAYLAND_DISPLAY={Display}"];
        if (xDisplay is not null)
        {
            all.Add($"DISPLAY={xDisplay}");
        }

        all.AddRange(command);
        System.Diagnostics.Process process = Launch(all);
        children.Add(process);
        return process;
    }

    /// <summary>Starts a program in the build root as another user, with the displays set.</summary>
    /// <param name="userSpec">The numeric user and group, such as 1001:1001.</param>
    /// <param name="xDisplay">The X11 display, or null.</param>
    /// <param name="command">The program and arguments.</param>
    public System.Diagnostics.Process StartProgramAs(string userSpec, string? xDisplay, params string[] command)
    {
        List<string> all = ["--user", userSpec, "env", "XDG_RUNTIME_DIR=/run/autosys", $"WAYLAND_DISPLAY={Display}"];
        if (xDisplay is not null)
        {
            all.Add($"DISPLAY={xDisplay}");
        }

        all.AddRange(command);
        System.Diagnostics.Process process = Launch(all);
        children.Add(process);
        return process;
    }

    /// <summary>Waits until a window matching a predicate is listed.</summary>
    /// <param name="match">The predicate.</param>
    /// <param name="seconds">How long to wait.</param>
    public async Task<WindowInfo> WaitForWindow(Func<WindowInfo, bool> match, int seconds = 15)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < deadline)
        {
            WindowInfo? found = (await Client.ListWindows()).FirstOrDefault(match);
            if (found is not null)
            {
                return found;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("The expected window did not appear.");
    }

    /// <summary>Reads the current state of a window.</summary>
    /// <param name="id">The window identifier.</param>
    public async Task<WindowInfo> Get(int id)
        => (await Client.ListWindows()).Single(w => w.Id == id);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        try
        {
            await Client.Quit();
        }
        catch (Exception exception) when (exception is IOException or CompositorException or InvalidOperationException)
        {
        }

        await Client.DisposeAsync();
        foreach (System.Diagnostics.Process child in children)
        {
            if (!child.WaitForExit(5000))
            {
                Kill(child);
            }
        }

        if (compositor is not null)
        {
            if (!compositor.WaitForExit(5000))
            {
                Kill(compositor);
            }

            compositor.Dispose();
        }

        SudoRemove(runDirectory);
    }

    private System.Diagnostics.Process Launch(IReadOnlyList<string> arguments)
    {
        System.Diagnostics.ProcessStartInfo info = new(ChrootRoot.Runner) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["AUTOSYS_RUN"] = runDirectory;
        return System.Diagnostics.Process.Start(info)!;
    }
}
