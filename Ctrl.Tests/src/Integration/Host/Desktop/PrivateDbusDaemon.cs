namespace Markwardt.ControlScript.Tests;

internal sealed class PrivateDbusDaemon : IDisposable
{
    private readonly TemporaryFolder folder = new();
    private readonly Process? process;

    public PrivateDbusDaemon()
    {
        if (Locate("dbus-daemon") is not string program)
        {
            return;
        }

        string socket = folder.Combine("bus");
        ProcessStartInfo info = new(program)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        info.ArgumentList.Add("--session");
        info.ArgumentList.Add("--nofork");
        info.ArgumentList.Add("--print-address=1");
        info.ArgumentList.Add($"--address=unix:path={socket}");
        info.Environment["XDG_RUNTIME_DIR"] = folder.Path;
        Process started = Process.Start(info)!;
        started.ErrorDataReceived += (_, _) => { };
        started.BeginErrorReadLine();
        string? line = started.StandardOutput.ReadLine();
        if (string.IsNullOrWhiteSpace(line))
        {
            started.Kill(true);
            started.Dispose();
            return;
        }

        process = started;
        Address = line.Trim();
    }

    public bool IsAvailable => process is not null;

    public string Address { get; } = string.Empty;

    public DbusBusLocator Locator()
        => new(name => name == "DBUS_SESSION_BUS_ADDRESS" ? Address : null);

    public DbusTransport Transport()
        => new(new SocketDbusConnector(Locator(), new DbusCodec()));

    public static string? Locate(string program)
        => (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(':', StringSplitOptions.RemoveEmptyEntries).Select(directory => Path.Combine(directory, program)).FirstOrDefault(File.Exists);

    public void Dispose()
    {
        if (process is not null)
        {
            try
            {
                process.Kill(true);
                process.WaitForExit(5000);
            }
            catch (InvalidOperationException)
            {
            }

            process.Dispose();
        }

        folder.Dispose();
    }
}
