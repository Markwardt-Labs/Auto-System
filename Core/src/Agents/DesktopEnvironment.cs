namespace Markwardt.AutoSystem;

/// <summary>Brings the display variables of the running desktop into this program, which is not started by it.</summary>
public interface IDesktopEnvironment
{
    /// <summary>Sets the variables the desktop published, for the programs started from now on. Does nothing while there is no desktop.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task Apply(CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="path">The file the compositor writes, with one <c>name=value</c> per line.</param>
public sealed class DesktopEnvironment(string path) : IDesktopEnvironment
{
    private readonly HashSet<string> names = ["WAYLAND_DISPLAY", "DISPLAY", "AUTOSYS_IPC_SOCKET", "AUTOSYS_THUMB_DIR"];

    /// <inheritdoc />
    public async Task Apply(CancellationToken cancellation = default)
    {
        string[] lines;
        try
        {
            lines = await File.ReadAllLinesAsync(path, cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (string line in lines)
        {
            int split = line.IndexOf('=', StringComparison.Ordinal);
            if (split > 0 && names.Contains(line[..split]))
            {
                Environment.SetEnvironmentVariable(line[..split], line[(split + 1)..]);
            }
        }
    }
}
