namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl &lt;file&gt; [args...]</c>: runs a file in the foreground like a program, streaming its output and exiting with the instance's exit code. It runs in this process, or with <c>--daemon</c> in a background runtime that stays up and so spares the next run the startup of one.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class ForegroundCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "<file>",
        Usage = "[--daemon] [--headless] [--allow <Permission>,...] <file.ctrl> [args...]",
        Summary = "Runs a file in the foreground; everything after the file goes to the script (--help asks it for its usage)",
        MinimumPositionals = 1,
        PassThroughAfterFirst = true,
        Flags =
        [
            new() { Name = "daemon", Description = "run in a background runtime, started if none is listening" },
            new() { Name = "headless", Description = "render windows only offscreen" },
            new() { Name = "allow", TakesValue = true, Repeatable = true, Description = "permissions a headless run may grant" },
        ],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        string file = invocation.Resolve(invocation.Arguments.Positionals[0]);
        using CancellationTokenSource interrupted = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        int signal = 0;
        using PosixSignalRegistration interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, context =>
        {
            context.Cancel = true;
            signal = 130;
            interrupted.Cancel();
        });
        using PosixSignalRegistration terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
        {
            context.Cancel = true;
            signal = 143;
            interrupted.Cancel();
        });
        try
        {
            int? relayed = invocation.Arguments.Has("daemon") ? await RunInRuntime(invocation, file, interrupted.Token) : null;
            int exitCode = relayed ?? await RunHere(invocation, file, interrupted.Token);
            return signal != 0 ? signal : exitCode;
        }
        catch (OperationCanceledException) when (interrupted.IsCancellationRequested)
        {
            return signal;
        }
    }

    private async ValueTask<int> RunHere(CommandInvocation invocation, string file, CancellationToken interrupted)
    {
        bool headless = invocation.Arguments.Has("headless") || !services.Environment.HasDisplay;
        string[] allow = [.. invocation.Arguments.Values("allow").SelectMany(value => value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))];
        await using IRuntimeHost host = services.Hosts.Create(new RuntimeHostOptions { RuntimeName = invocation.Options.Runtime, Headless = headless, Allow = allow });
        IProgramRunner runner = new ProgramRunner(host.Manager, host.Host.Log, services.Tooling, services.Files);
        StartRequest request = new()
        {
            File = file,
            Arguments = invocation.Arguments.Rest,
            Headless = headless,
            StartedBy = "cli",
            Console = TerminalConsole(invocation),
            WorkingDirectory = invocation.WorkingDirectory,
        };
        return await runner.Run(request, new ProgramTerminal { Output = invocation.Output, Error = invocation.Error, Format = invocation.Format }, interrupted);
    }

    // Reading blocks until there is input, so it is done away from the script, whose other tasks go on and which can still be interrupted.
    private OnDemandConsole TerminalConsole(CommandInvocation invocation)
    {
        IClientInput input = new ClientInput(invocation.Streams);
        return new OnDemandConsole(console => _ = Task.Run(() =>
        {
            (string text, bool end) = input.Read();
            console.Supply(text, end);
        }, CancellationToken.None), invocation.Error);
    }

    private async Task SendInput(IIpcClient connection, IClientInput input)
    {
        (string text, bool end) = input.Read();
        try
        {
            await connection.Call("exec.input", new JsonObject { ["text"] = text, ["end"] = end });
        }
        catch (Exception exception) when (exception is IpcException or IOException or ObjectDisposedException or InvalidOperationException)
        {
            // The program or the connection has ended, which the reply to exec reports.
        }
    }

    // Null means no runtime could take the program, so it has not run.
    private async ValueTask<int?> RunInRuntime(CommandInvocation invocation, string file, CancellationToken interrupted)
    {
        IIpcClient client;
        try
        {
            client = await services.Runtime.Start(invocation, interrupted);
        }
        catch (Exception exception) when (exception is RuntimeUnreachableException or IpcException)
        {
            return null;
        }

        await using IIpcClient connection = client;
        IClientInput input = new ClientInput(invocation.Streams);
        connection.Notified += (method, parameters) =>
        {
            if (method == "output" && parameters["text"]?.GetValue<string>() is { } text)
            {
                TextWriter target = parameters["stream"]?.GetValue<string>() == "out" ? invocation.Output : invocation.Error;
                target.Write(text);
                target.Flush();
            }
            else if (method == "exec.read")
            {
                // Reading blocks, and this thread has to go on taking what the runtime sends.
                _ = Task.Run(() => SendInput(connection, input), CancellationToken.None);
            }
        };
        JsonObject request = new()
        {
            ["file"] = file,
            ["args"] = new JsonArray([.. invocation.Arguments.Rest.Select(argument => (JsonNode?)JsonValue.Create(argument))]),
            ["cwd"] = invocation.WorkingDirectory,
            ["format"] = invocation.Format.ToString(),
            ["headless"] = invocation.Arguments.Has("headless"),
            ["input"] = true,
        };
        try
        {
            // A runtime too old to take input does not know this method, and would give the script an empty one.
            await connection.Call("exec.input", cancellation: CancellationToken.None);
            Task<JsonNode?> result = connection.Call("exec", request, CancellationToken.None).AsTask();
            using CancellationTokenRegistration stop = interrupted.Register(() => _ = connection.Call("exec.stop").AsTask());
            return (await result)?["exitCode"]?.GetValue<int>() ?? (int)ExitCode.Failure;
        }
        catch (IpcException failure) when (failure.Code == IpcErrorCode.MethodNotFound)
        {
            return null;
        }
        catch (IpcException failure)
        {
            invocation.Error.WriteLine($"ctrl: {failure.Message}");
            return (int)(failure.Transport ? ExitCode.Unreachable : ExitCode.Failure);
        }
    }
}
