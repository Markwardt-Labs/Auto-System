namespace Markwardt.AutoSystem;

/// <summary>Reads the system log of a boot.</summary>
public interface IBootLog
{
    /// <summary>Reads the log of the current boot or the one before it.</summary>
    /// <param name="everything">True for every message, false for warnings and errors only.</param>
    /// <param name="previousBoot">True for the boot before the current one.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The newest lines of the log, or a sentence saying why it could not be read.</returns>
    Task<string> Read(bool everything, bool previousBoot, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class BootLog(IProcessRunner runner, int lines = 400) : IBootLog
{
    /// <inheritdoc />
    public async Task<string> Read(bool everything, bool previousBoot, CancellationToken cancellation = default)
    {
        List<string> arguments = ["-n", "journalctl", "-b", previousBoot ? "-1" : "0", "--no-pager", "-n", lines.ToString(CultureInfo.InvariantCulture)];
        if (!everything)
        {
            arguments.AddRange(["-p", "warning"]);
        }

        ProcessResult result = await runner.Run("sudo", arguments, null, cancellation);
        if (!result.Succeeded)
        {
            return string.IsNullOrWhiteSpace(result.Error) ? "The log could not be read." : result.Error.Trim();
        }

        return string.IsNullOrWhiteSpace(result.Output) ? (everything ? "The log is empty." : "No warnings or errors.") : result.Output.TrimEnd();
    }
}
