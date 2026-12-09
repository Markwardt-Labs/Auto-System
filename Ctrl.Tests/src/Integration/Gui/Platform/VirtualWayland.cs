#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the tests run on

namespace Markwardt.ControlScript.Tests;

/// <summary>
/// A private Wayland session for one test: a headless <c>mutter</c> compositor on a private D-Bus, with its own home,
/// configuration and runtime folders. Nothing in it can reach the desktop of the person running the tests, because no
/// process is given their display, bus or runtime folder. The bus has no service files, so it cannot start services that
/// would outlive the test.
/// </summary>
internal sealed class VirtualWayland : IAsyncDisposable
{
    public static async Task<VirtualWayland> Start()
    {
        VirtualWayland session = new();
        try
        {
            session.Launch("dbus-daemon", null, "--config-file=" + session.folder.Combine("bus.conf"), "--nofork");
            await session.WaitFor(() => File.Exists(session.folder.Combine("run", "bus")), "the private D-Bus");
            session.Launch("mutter", null, "--headless", "--wayland", "--no-x11", "--virtual-monitor", "1280x800", "--wayland-display", session.display);
            await session.WaitFor(() => File.Exists(session.folder.Combine("run", session.display)), "the virtual compositor");
            session.environment["WAYLAND_DISPLAY"] = session.display;
            session.environment["XDG_SESSION_TYPE"] = "wayland";
            session.environment["XDG_CURRENT_DESKTOP"] = "GNOME";
            return session;
        }
        catch
        {
            await session.DisposeAsync();
            throw;
        }
    }

    private VirtualWayland()
    {
        string root = new ToolingExamples().Root;
        binary = Directory.GetFiles(Path.Combine(root, "Ctrl", "bin"), "ctrl", SearchOption.AllDirectories)
            .Where(path => File.Exists(Path.Combine(Path.GetDirectoryName(path)!, "libhostpolicy.so")))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault() ?? throw new FileNotFoundException("The self-contained ctrl binary was not found under Ctrl/bin; build the Ctrl project first");
        foreach (string name in new[] { "home", "run", "config/ctrl", "data", "state", "cache", "scripts" })
        {
            Directory.CreateDirectory(folder.Combine(name));
        }

        File.SetUnixFileMode(folder.Combine("run"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        File.SetUnixFileMode(Scripts, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        string settings = folder.Combine("config", "ctrl", "config.json");
        File.WriteAllText(settings, $$"""{"trustedDirs":[{"path":"{{Scripts}}","maximumPermissions":["ReadWindows"]}],"remoteControl":true}""");
        File.SetUnixFileMode(settings, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.WriteAllText(folder.Combine("bus.conf"), $"""
            <busconfig>
              <type>session</type>
              <listen>unix:path={folder.Combine("run", "bus")}</listen>
              <policy context="default">
                <allow send_destination="*" eavesdrop="true"/>
                <allow eavesdrop="true"/>
                <allow own="*"/>
              </policy>
            </busconfig>
            """);
        environment = new()
        {
            ["PATH"] = "/usr/local/bin:/usr/bin:/bin",
            ["LANG"] = "C.UTF-8",
            ["HOME"] = folder.Combine("home"),
            ["XDG_RUNTIME_DIR"] = folder.Combine("run"),
            ["XDG_CONFIG_HOME"] = folder.Combine("config"),
            ["XDG_DATA_HOME"] = folder.Combine("data"),
            ["XDG_STATE_HOME"] = folder.Combine("state"),
            ["XDG_CACHE_HOME"] = folder.Combine("cache"),
            ["DBUS_SESSION_BUS_ADDRESS"] = "unix:path=" + folder.Combine("run", "bus"),
            ["DBUS_SYSTEM_BUS_ADDRESS"] = "unix:path=" + folder.Combine("run", "no-system-bus"),
            ["GSETTINGS_BACKEND"] = "memory",
        };
    }

    private readonly TemporaryFolder folder = new();
    private readonly List<Process> processes = [];
    private readonly Dictionary<string, string> environment;
    private readonly string display = "ctrl-test-wayland";
    private readonly string binary;
    private readonly StringBuilder daemonOutput = new();

    public string Scripts => folder.Combine("scripts");

    public string DaemonOutput
    {
        get
        {
            lock (daemonOutput)
            {
                return daemonOutput.ToString();
            }
        }
    }

    public string Write(string name, string text)
    {
        string path = folder.Combine("scripts", name);
        File.WriteAllText(path, text);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return path;
    }

    public void StartDaemon()
        => Launch(binary, daemonOutput, new Dictionary<string, string> { ["WAYLAND_DEBUG"] = "1" }, "daemon", "--foreground");

    public Process Command(params string[] arguments)
        => Create(binary, null, arguments);

    public async Task<CliResult> Run(params string[] arguments)
    {
        using Process process = Command(arguments);
        process.Start();
        process.StandardInput.Close();
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        using CancellationTokenSource limit = new(TimeSpan.FromSeconds(30));
        try
        {
            await process.WaitForExitAsync(limit.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(true);
            throw new TimeoutException($"ctrl {string.Join(' ', arguments)} did not finish");
        }

        return new CliResult(process.ExitCode, await output, await error);
    }

    public async Task WaitFor(Func<bool> condition, string what)
    {
        Stopwatch waited = Stopwatch.StartNew();
        while (!condition())
        {
            if (waited.Elapsed > TimeSpan.FromSeconds(20))
            {
                throw new TimeoutException($"Gave up waiting for {what}");
            }

            await Task.Delay(50);
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (Process process in Enumerable.Reverse(processes))
        {
            if (!process.HasExited)
            {
                process.Kill(true);
                await process.WaitForExitAsync();
            }

            process.Dispose();
        }

        folder.Dispose();
    }

    private Process Create(string program, IReadOnlyDictionary<string, string>? extra, params string[] arguments)
    {
        ProcessStartInfo start = new(program) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = folder.Combine("scripts") };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment.Clear();
        foreach (KeyValuePair<string, string> variable in environment.Concat(extra ?? new Dictionary<string, string>()))
        {
            start.Environment[variable.Key] = variable.Value;
        }

        return new Process { StartInfo = start };
    }

    private void Launch(string program, StringBuilder? capture, params string[] arguments)
        => Launch(program, capture, null, arguments);

    private void Launch(string program, StringBuilder? capture, IReadOnlyDictionary<string, string>? extra, params string[] arguments)
    {
        Process process = Create(program, extra, arguments);
        void Keep(object sender, DataReceivedEventArgs line)
        {
            if (capture is not null && line.Data is not null)
            {
                lock (capture)
                {
                    capture.AppendLine(line.Data);
                }
            }
        }

        process.OutputDataReceived += Keep;
        process.ErrorDataReceived += Keep;
        process.Start();
        processes.Add(process);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
    }
}
