namespace Markwardt.ControlScript.Tests;

[AttributeUsage(AttributeTargets.Method)]
public sealed class PtyFactAttribute : FactAttribute
{
    private static readonly Lazy<string?> problem = new(Probe);

    private static string? Probe()
    {
        if (!OperatingSystem.IsLinux() || !File.Exists("/bin/sh"))
        {
            return "A pseudo-terminal needs Linux and /bin/sh.";
        }

        try
        {
            ITerminalProcess process = new ITerminalProcess.Factory().Start(new TerminalLaunch { Program = "/bin/sh", Arguments = ["-c", "exit 0"] });
            process.DisposeAsync().AsTask().GetAwaiter().GetResult();
            return null;
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException or DllNotFoundException or EntryPointNotFoundException)
        {
            return $"A pseudo-terminal cannot be opened here: {exception.Message}";
        }
    }

    public PtyFactAttribute()
        => Skip = problem.Value;
}
