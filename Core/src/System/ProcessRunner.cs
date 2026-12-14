namespace Markwardt.AutoSystem;

/// <summary>Runs external programs without a shell.</summary>
public interface IProcessRunner
{
    /// <summary>Runs a program to completion.</summary>
    /// <param name="file">The program.</param>
    /// <param name="arguments">The arguments, passed without a shell.</param>
    /// <param name="options">Optional settings.</param>
    /// <param name="cancellation">Cancels the run and kills the process.</param>
    Task<ProcessResult> Run(string file, IEnumerable<string> arguments, ProcessOptions? options = null, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class ProcessRunner : IProcessRunner
{
    /// <inheritdoc />
    public async Task<ProcessResult> Run(string file, IEnumerable<string> arguments, ProcessOptions? options = null, CancellationToken cancellation = default)
    {
        ProcessStartInfo info = new(file)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = options?.Input is not null,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = options?.WorkingDirectory ?? string.Empty,
        };
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        foreach ((string key, string? value) in options?.Environment ?? new Dictionary<string, string?>())
        {
            if (value is null)
            {
                info.Environment.Remove(key);
            }
            else
            {
                info.Environment[key] = value;
            }
        }

        using Process process = new() { StartInfo = info };
        StringBuilder output = new();
        StringBuilder error = new();
        Lock lines = new();
        // The two streams arrive on their own threads, and whoever listens is told one line at a time.
        Action<string>? onLine = options?.OnLine is { } listener
            ? line =>
            {
                lock (lines)
                {
                    listener(line);
                }
            }
        : null;
        process.OutputDataReceived += (_, e) => Collect(e.Data, output, onLine);
        process.ErrorDataReceived += (_, e) => Collect(e.Data, error, onLine);
        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            return new ProcessResult(127, string.Empty, exception.Message);
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        // Writing blocks while the program does not read, so it goes on beside the wait that can be cancelled.
        Task feeding = options?.Input is string input ? Task.Run(() => Feed(process.StandardInput, input), CancellationToken.None) : Task.CompletedTask;
        try
        {
            await process.WaitForExitAsync(cancellation);
            await feeding.WaitAsync(cancellation);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        process.WaitForExit();
        return new ProcessResult(process.ExitCode, output.ToString(), error.ToString());
    }

    private async Task Feed(StreamWriter target, string input)
    {
        try
        {
            await target.WriteAsync(input);
            target.Close();
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // A program may end without having read all it was given.
        }
    }

    private void Collect(string? line, StringBuilder target, Action<string>? onLine)
    {
        if (line is null)
        {
            return;
        }

        lock (target)
        {
            target.AppendLine(line);
        }

        onLine?.Invoke(line);
    }
}
