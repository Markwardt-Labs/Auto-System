namespace Markwardt.AutoSystem.Service;

/// <summary>Tells the start script of the service that this build works: the count of failed starts is cleared and the program is kept as the one to fall back to.</summary>
internal interface IServiceHealth
{
    /// <summary>Clears the count of failed starts, for a program that ends on request.</summary>
    void Clear();

    /// <summary>Waits until the program has run for a while, then clears the count and keeps a copy of the program.</summary>
    /// <param name="cancellation">Cancels the wait.</param>
    Task Confirm(CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="directory">Where the count and the copy are.</param>
/// <param name="program">The running program.</param>
/// <param name="settle">How long the program has to run to count as working.</param>
internal sealed class ServiceHealth(string directory, string? program, TimeSpan settle) : IServiceHealth
{
    private string Failures => Path.Combine(directory, "failures");

    private string Good => Path.Combine(directory, "auto-agent.good");

    /// <inheritdoc />
    public void Clear()
    {
        try
        {
            File.Delete(Failures);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <inheritdoc />
    public async Task Confirm(CancellationToken cancellation = default)
    {
        await Task.Delay(settle, cancellation);
        Clear();
        if (program is null || Path.GetFullPath(program) == Path.GetFullPath(Good))
        {
            return;
        }

        try
        {
            FileInfo running = new(program);
            FileInfo kept = new(Good);
            if (kept.Exists && kept.Length == running.Length && kept.LastWriteTimeUtc == running.LastWriteTimeUtc)
            {
                return;
            }

            Directory.CreateDirectory(directory);
            string partial = Good + ".part";
            File.Copy(program, partial, overwrite: true);
            File.SetLastWriteTimeUtc(partial, running.LastWriteTimeUtc);
            File.Move(partial, Good, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("This build could not be kept to fall back to: " + exception.Message);
        }
    }
}
