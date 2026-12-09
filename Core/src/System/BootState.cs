namespace Markwardt.AutoSystem;

/// <summary>Reads the markers the compositor start script leaves about how the display started.</summary>
public interface IBootState
{
    /// <summary>Gets what the user should be told, or null when the display started normally.</summary>
    BootNotice? Notice { get; }

    /// <summary>Forgets the notice: an unexpected restart is cleared for good, software rendering only until the next start.</summary>
    void Dismiss();
}

/// <inheritdoc />
public sealed class BootState(AutoSystemPaths paths) : IBootState
{
    private bool dismissedSoftware;

    /// <inheritdoc />
    public BootNotice? Notice
    {
        get
        {
            if (File.Exists(Path.Combine(paths.RuntimeDirectory, "abnormal-exit")))
            {
                return new BootNotice("The display stopped unexpectedly and was restarted.");
            }

            return !dismissedSoftware && File.Exists(Path.Combine(paths.RuntimeDirectory, "software-fallback"))
                ? new BootNotice("The display failed to start with the graphics driver, so it is drawn in software. It works but is slower; ask the agent to look into it.")
                : null;
        }
    }

    /// <inheritdoc />
    public void Dismiss()
    {
        string marker = Path.Combine(paths.RuntimeDirectory, "abnormal-exit");
        if (File.Exists(marker))
        {
            File.Delete(marker);
        }
        else
        {
            dismissedSoftware = true;
        }
    }
}
