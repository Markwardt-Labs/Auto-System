namespace Markwardt.ControlScript;

/// <summary>
/// A <see cref="System.Diagnostics.Process"/> whose output is pumped into channels as it arrives, so that lines can be consumed as a stream or collected.
/// </summary>
internal sealed class RunningProcess : IRunningProcess
{
    /// <summary>
    /// The lines of one stream that nothing has read yet, and how many characters they hold.
    /// </summary>
    private sealed class Backlog
    {
        public Channel<string> Lines { get; } = Channel.CreateUnbounded<string>();

        public long Unread;

        public bool IsOverflowing;
    }

    /// <summary>
    /// Starts observing a launched process.
    /// </summary>
    /// <param name="process">The launched process, with redirected streams.</param>
    /// <param name="spec">What was started.</param>
    /// <param name="signals">Sends signals.</param>
    /// <param name="collect">Whether the output is collected as text instead of being offered line by line.</param>
    public RunningProcess(System.Diagnostics.Process process, ProcessSpec spec, ISignalSender signals, bool collect)
    {
        this.collect = collect;
        this.process = process;
        this.signals = signals;
        IsDetached = spec.Detached;
        started = DateTimeOffset.UtcNow;
        ProcessId = process.Id;
        maximum = spec.MaximumOutput;
        overflowed = spec.Overflowed;
        exit = process.WaitForExitAsync();
        OutputDone = Task.WhenAll(
            Pump(process.StandardOutput, standardOutput, collectedOutput, spec.MergeErrorOutput),
            Pump(process.StandardError, spec.MergeErrorOutput ? standardOutput : standardError, spec.MergeErrorOutput ? collectedOutput : collectedError, spec.MergeErrorOutput));
        _ = OutputDone.ContinueWith(_ =>
        {
            standardOutput.Lines.Writer.TryComplete();
            standardError.Lines.Writer.TryComplete();
        }, TaskScheduler.Default);
    }

    private readonly System.Diagnostics.Process process;
    private readonly ISignalSender signals;
    private readonly DateTimeOffset started;
    private readonly long maximum;
    private readonly bool collect;
    private readonly Task exit;
    private readonly StringBuilder collectedOutput = new();
    private readonly StringBuilder collectedError = new();
    private readonly Action<string>? overflowed;
    private readonly Backlog standardOutput = new();
    private readonly Backlog standardError = new();
    private string? sentSignal;

    /// <inheritdoc />
    public int ProcessId { get; }

    /// <inheritdoc />
    public bool IsDetached { get; }

    /// <inheritdoc />
    public bool IsRunning => !exit.IsCompleted;

    /// <inheritdoc />
    public int? ExitCode => exit.IsCompletedSuccessfully ? process.ExitCode : null;

    /// <summary>
    /// Gets a task that completes when the process exits.
    /// </summary>
    public Task Exit => exit;

    /// <summary>
    /// Gets a task that completes when both output streams reached their end, which a descendant that outlives the process can delay.
    /// </summary>
    public Task OutputDone { get; }

    /// <summary>
    /// Gets the text collected so far from standard output (and error output when merged), when collecting.
    /// </summary>
    public string CollectedOutput => Text(collectedOutput);

    /// <summary>
    /// Gets the text collected so far from error output, when collecting.
    /// </summary>
    public string CollectedError => Text(collectedError);

    private string Text(StringBuilder builder)
    {
        lock (builder)
        {
            return builder.ToString();
        }
    }

    private async Task Pump(StreamReader reader, Backlog backlog, StringBuilder collected, bool merged)
    {
        StringBuilder line = new();
        bool cut = false;
        char[] buffer = new char[8192];
        try
        {
            int read;
            while ((read = await reader.ReadAsync(buffer)) > 0)
            {
                if (collect)
                {
                    lock (collected)
                    {
                        collected.Append(buffer, 0, (int)Math.Max(0, Math.Min(read, maximum - collected.Length)));
                    }

                    continue;
                }

                for (int index = 0; index < read; index++)
                {
                    if (buffer[index] != '\n')
                    {
                        if (line.Length < maximum)
                        {
                            line.Append(buffer[index]);
                        }
                        else
                        {
                            cut |= buffer[index] != '\r';
                        }

                        continue;
                    }

                    Offer(backlog, line, cut);
                    cut = false;
                }
            }

            if (line.Length > 0)
            {
                Offer(backlog, line, cut);
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException)
        {
        }
        finally
        {
            if (!merged)
            {
                backlog.Lines.Writer.TryComplete();
            }
        }
    }

    // The bound is on what waits to be read, not on what has passed, so that a program that is followed for months keeps being heard.
    private void Offer(Backlog backlog, StringBuilder line, bool cut)
    {
        string text = line.Length > 0 && line[^1] == '\r' ? line.ToString(0, line.Length - 1) : line.ToString();
        line.Clear();
        if (maximum <= 0)
        {
            return;
        }

        long unread = Interlocked.Read(ref backlog.Unread);
        bool fits = unread == 0 || unread + text.Length + 1 <= maximum;
        if (fits && !cut)
        {
            if (unread <= maximum / 2)
            {
                backlog.IsOverflowing = false;
            }
        }
        else if (!backlog.IsOverflowing)
        {
            backlog.IsOverflowing = true;
            overflowed?.Invoke(cut
                ? $"A line of process {ProcessId} was longer than {maximum} characters and was cut"
                : $"Output of process {ProcessId} is being dropped: more than {maximum} characters were waiting to be read");
        }

        if (fits)
        {
            Interlocked.Add(ref backlog.Unread, text.Length + 1);
            backlog.Lines.Writer.TryWrite(text);
        }
    }

    private async ValueTask<string?> Read(Backlog backlog, CancellationToken cancellation = default)
    {
        while (await backlog.Lines.Reader.WaitToReadAsync(cancellation))
        {
            if (backlog.Lines.Reader.TryRead(out string? line))
            {
                Interlocked.Add(ref backlog.Unread, -(line.Length + 1));
                return line;
            }
        }

        return null;
    }

    private string? SignalName(int number)
        => number switch
        {
            1 => "Hangup",
            2 => "Interrupt",
            9 => "Kill",
            15 => "Terminate",
            _ => null,
        };

    /// <summary>
    /// Describes how the process ended.
    /// </summary>
    /// <param name="output">The collected output.</param>
    /// <param name="errorOutput">The collected error output.</param>
    /// <param name="timedOut">Whether a timeout killed it.</param>
    /// <returns>The outcome.</returns>
    public ProcessOutcome Outcome(string output, string errorOutput, bool timedOut)
    {
        int code = process.ExitCode;
        string? signal = sentSignal ?? (code is > 128 and < 160 ? SignalName(code - 128) : null);
        return new ProcessOutcome { ExitCode = code, Signal = signal, Output = output, ErrorOutput = errorOutput, Duration = DateTimeOffset.UtcNow - started, TimedOut = timedOut };
    }

    /// <inheritdoc />
    public void SendSignal(int signal)
    {
        if (signal is 9 or 15 or 2 or 1)
        {
            sentSignal ??= SignalName(signal);
        }

        signals.SendToTree(ProcessId, signal);
    }

    /// <inheritdoc />
    public async Task WaitForExit(CancellationToken cancellation = default)
        => await exit.WaitAsync(cancellation);

    /// <inheritdoc />
    public ValueTask<string?> NextLine(CancellationToken cancellation = default)
        => Read(standardOutput, cancellation);

    /// <inheritdoc />
    public ValueTask<string?> NextErrorLine(CancellationToken cancellation = default)
        => Read(standardError, cancellation);

    /// <inheritdoc />
    public async ValueTask Write(string text, CancellationToken cancellation = default)
    {
        try
        {
            await process.StandardInput.WriteAsync(text.AsMemory(), cancellation);
            await process.StandardInput.FlushAsync(cancellation);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException)
        {
            throw ScriptException.ProcessError("The process no longer reads its input");
        }
    }

    /// <inheritdoc />
    public void CloseInput()
    {
        try
        {
            process.StandardInput.Close();
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException)
        {
        }
    }

    /// <inheritdoc />
    public async ValueTask<ProcessOutcome> Wait(CancellationToken cancellation = default)
    {
        await exit.WaitAsync(cancellation);
        return Outcome(string.Empty, string.Empty, false);
    }

    /// <inheritdoc />
    public void Kill(string signal)
        => SendSignal(signals.Number(BuiltinEnumerations.Find("Signal")!.Member(signal)));
}
