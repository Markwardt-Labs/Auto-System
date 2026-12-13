namespace Markwardt.ControlScript;

/// <summary>
/// The methods behind <c>ctrl --daemon &lt;file&gt;</c>: <c>exec</c> runs a file like a program in this runtime, sending its output to the client and answering with its exit code, <c>exec.input</c> gives it the standard
/// input it asked for, and <c>exec.stop</c> interrupts it.
/// </summary>
/// <param name="runner">Runs the program.</param>
/// <param name="headless">Whether the runtime renders only offscreen.</param>
internal sealed class ExecMethods(IProgramRunner runner, bool headless) : IIpcMethodGroup
{
    private readonly TimeSpan quietBeforeTrim = TimeSpan.FromSeconds(2);
    private readonly ConcurrentDictionary<int, CancellationTokenSource> running = new();
    private readonly ConcurrentDictionary<int, IOnDemandConsole> consoles = new();
    private int finished;

    /// <inheritdoc />
    public void Register(IIpcMethodTable table)
    {
        table.Register("exec", Execute);
        table.Register("exec.input", Input);
        table.Register("exec.stop", Stop);
    }

    private async ValueTask<JsonNode?> Execute(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        string file = request.Parameters.RequiredString("file");
        IReadOnlyList<string> arguments = request.Parameters.Strings("args");
        string? workingDirectory = request.Parameters.OptionalString("cwd");
        OutputFormat format = Enum.TryParse(request.Parameters.OptionalString("format"), true, out OutputFormat parsed) ? parsed : OutputFormat.Compact;
        using CancellationTokenSource interrupted = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        if (!running.TryAdd(session.Number, interrupted))
        {
            throw new IpcException(IpcErrorCode.InvalidRequest, "This connection already runs a program", "ValueError");
        }

        try
        {
            bool abandoned = false;
            int exitCode;
            await using (OutputRelay relay = new(session, () =>
            {
                abandoned = true;
                _ = interrupted.CancelAsync();
            }))
            {
                IOnDemandConsole console;
                if (request.Parameters.Flag("input"))
                {
                    console = consoles[session.Number] = new OnDemandConsole(_ => relay.RequestInput(), relay.Error);
                }
                else
                {
                    console = new OnDemandConsole(empty => empty.Supply(string.Empty, true), relay.Error);
                }

                StartRequest start = new()
                {
                    File = file,
                    Arguments = arguments,
                    Headless = headless || request.Parameters.Flag("headless"),
                    StartedBy = "cli",
                    Console = console,
                    WorkingDirectory = workingDirectory,
                };
                try
                {
                    exitCode = await runner.Run(start, new ProgramTerminal { Output = relay.Output, Error = relay.Error, Format = format }, interrupted.Token);
                }
                catch (OperationCanceledException) when (interrupted.IsCancellationRequested && !cancellation.IsCancellationRequested)
                {
                    exitCode = (int)ExitCode.Failure;
                }
            }

            if (abandoned)
            {
                throw new IpcException(IpcErrorCode.ApplicationError, "The program was stopped because its output was read too slowly", "ProcessError");
            }

            return new JsonObject { ["exitCode"] = exitCode };
        }
        finally
        {
            consoles.TryRemove(session.Number, out _);
            running.TryRemove(session.Number, out _);
            _ = Trim(Interlocked.Increment(ref finished));
        }
    }

    // A client also calls this before exec, with nothing to give, to learn whether the runtime takes input at all.
    private ValueTask<JsonNode?> Input(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        if (consoles.TryGetValue(session.Number, out IOnDemandConsole? console))
        {
            console.Supply(request.Parameters.OptionalString("text") ?? string.Empty, request.Parameters.Flag("end"));
        }

        return ValueTask.FromResult<JsonNode?>("ok");
    }

    // A runtime that waits for the next program would otherwise keep the memory of the last ones, as nothing allocates to make the collector run.
    private async Task Trim(int latest)
    {
        await Task.Delay(quietBeforeTrim);
        if (latest == Volatile.Read(ref finished) && running.IsEmpty)
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
        }
    }

    private async ValueTask<JsonNode?> Stop(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        if (running.TryGetValue(session.Number, out CancellationTokenSource? interrupted))
        {
            try
            {
                await interrupted.CancelAsync();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        return "ok";
    }
}
