namespace Markwardt.AutoSystem.Voice;

/// <summary>Records sound with a program that writes it to its standard output.</summary>
internal interface IRecorder
{
    /// <summary>Records until told to stop.</summary>
    /// <param name="command">The program and its arguments.</param>
    /// <param name="stop">Completes when enough was recorded.</param>
    /// <param name="cancellation">Stops the recording and gives up.</param>
    /// <returns>Everything the program wrote.</returns>
    Task<byte[]> Record(IReadOnlyList<string> command, Task stop, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class Recorder : IRecorder
{
    // Five minutes of 16 kHz 16 bit mono.
    private readonly int most = 16000 * 2 * 300;

    /// <inheritdoc />
    public async Task<byte[]> Record(IReadOnlyList<string> command, Task stop, CancellationToken cancellation = default)
    {
        ProcessStartInfo info = new(command[0]) { RedirectStandardOutput = true, RedirectStandardInput = true };
        foreach (string argument in command.Skip(1))
        {
            info.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(info) ?? throw new IOException($"'{command[0]}' could not be started.");
        process.StandardInput.Close();
        using MemoryStream recorded = new();
        Task copying = Copy(process.StandardOutput.BaseStream, recorded, cancellation);
        try
        {
            await Task.WhenAny(stop, copying).WaitAsync(cancellation);
        }
        finally
        {
            await End(process);
        }

        await copying.WaitAsync(TimeSpan.FromSeconds(5), cancellation);
        if (recorded.Length == 0 && process.ExitCode != 0 && !stop.IsCompleted)
        {
            throw new IOException($"'{command[0]}' could not record; it ended with code {process.ExitCode}.");
        }

        return recorded.ToArray();
    }

    // A polite signal, which sudo passes on to the recorder it runs; killing sudo would leave the recorder behind.
    private async Task End(Process process)
    {
        if (!process.HasExited)
        {
            _ = Signal(process.Id, 15);
        }

        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3));
        }
        catch (TimeoutException)
        {
            process.Kill(true);
            await process.WaitForExitAsync();
        }
    }

    private async Task Copy(Stream source, MemoryStream target, CancellationToken cancellation)
    {
        byte[] buffer = new byte[16384];
        int read;
        while ((read = await source.ReadAsync(buffer, cancellation)) > 0)
        {
            target.Write(buffer.AsSpan(0, Math.Min(read, (int)(most - target.Length))));
        }
    }

    [DllImport("libc", EntryPoint = "kill")]
    private static extern int Signal(int process, int signal);
}
