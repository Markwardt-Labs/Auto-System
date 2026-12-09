namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl run</c>: starts a file as an instance in the runtime.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class RunCommand(ICliServices services) : ICommand
{
    private readonly Regex durationPattern = new(@"^(\d+(?:\.\d+)?)(ms|s|m|h)?$", RegexOptions.CultureInvariant);

    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "run",
        Usage = "run [--wait] [--attach] [--timeout <duration>] [--name <name>] [--headless] [--allow <Permission>,...] <file> [args...]",
        Summary = "Starts a file as an instance; everything after the file goes to the script",
        MinimumPositionals = 1,
        PassThroughAfterFirst = true,
        Flags =
        [
            new() { Name = "wait", Description = "wait for the instance to end and exit with its exit code" },
            new() { Name = "attach", Description = "stream the instance log until it ends" },
            new() { Name = "timeout", TakesValue = true, Description = "end a wait after this long with exit code 124" },
            new() { Name = "name", TakesValue = true, Description = "the instance name" },
            new() { Name = "headless", Description = "start a headless runtime when none is running" },
            new() { Name = "allow", TakesValue = true, Repeatable = true, Description = "permissions a started headless runtime may grant" },
        ],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        string file = invocation.Resolve(invocation.Arguments.Positionals[0]);
        TimeSpan? timeout = ParseTimeout(invocation.Arguments.Value("timeout"));
        bool attach = invocation.Arguments.Has("attach");
        bool wait = invocation.Arguments.Has("wait") || attach;
        await using IIpcClient client = await services.Runtime.Start(invocation, cancellation);
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        if (timeout is { } span)
        {
            limit.CancelAfter(span);
        }

        JsonObject parameters = new()
        {
            ["file"] = file,
            ["args"] = new JsonArray([.. invocation.Arguments.Rest.Select(argument => (JsonNode?)JsonValue.Create(argument))]),
            ["name"] = invocation.Arguments.Value("name"),
            ["wait"] = wait && !attach,
            ["cwd"] = invocation.WorkingDirectory,
        };
        try
        {
            JsonNode? result = await client.Call("run", parameters, limit.Token);
            if (result?["diagnostics"] is not null)
            {
                return await PrintDiagnostics(invocation, file, result, cancellation);
            }

            if (result?["usage"] is { } usage)
            {
                invocation.Output.WriteLine(usage.GetValue<string>());
                return (int)ExitCode.Success;
            }

            string id = result?["id"]?.GetValue<string>() ?? string.Empty;
            if (!wait)
            {
                Print(invocation, result!, id);
                return (int)ExitCode.Success;
            }

            return attach ? await Attach(invocation, client, id, limit.Token) : Finish(invocation, result!);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellation.IsCancellationRequested)
        {
            invocation.Error.WriteLine($"timed out after {invocation.Arguments.Value("timeout")}");
            return (int)ExitCode.Timeout;
        }
    }

    private TimeSpan? ParseTimeout(string? text)
    {
        if (text is null)
        {
            return null;
        }

        Match match = durationPattern.Match(text);
        if (!match.Success)
        {
            throw new UsageException($"'{text}' is not a duration; use 500ms, 30s, 5m or 1h") { Usage = Spec.Usage };
        }

        double amount = double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        return match.Groups[2].Value switch
        {
            "ms" => TimeSpan.FromMilliseconds(amount),
            "m" => TimeSpan.FromMinutes(amount),
            "h" => TimeSpan.FromHours(amount),
            _ => TimeSpan.FromSeconds(amount),
        };
    }

    private void Print(CommandInvocation invocation, JsonNode result, string id)
    {
        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, result);
        }
        else
        {
            invocation.Output.WriteLine(invocation.Format == OutputFormat.Human ? $"started {id}" : id);
        }
    }

    private int Finish(CommandInvocation invocation, JsonNode result)
    {
        int exitCode = Math.Clamp(result["exitCode"]?.GetValue<int>() ?? 0, 0, 255);
        bool hasError = result["error"]?.GetValueKind() == JsonValueKind.String;
        if (invocation.Format == OutputFormat.Json)
        {
            JsonObject tagged = result.AsObject();
            if (hasError || result["result"] is not null)
            {
                tagged["untrusted"] = true;
            }

            services.Json.Indented(invocation.Output, tagged);
        }
        else if (result["result"] is { } value)
        {
            invocation.Output.WriteLine(services.Json.Text(value).Untrusted());
        }

        if (hasError)
        {
            invocation.Error.WriteLine($"error: {result["error"]!.GetValue<string>().Untrusted()}");
        }

        return exitCode;
    }

    private async ValueTask<int> PrintDiagnostics(CommandInvocation invocation, string file, JsonNode result, CancellationToken cancellation = default)
    {
        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, new JsonObject { ["file"] = file, ["ok"] = false, ["diagnostics"] = result["diagnostics"]!.DeepClone() });
        }
        else
        {
            IReadOnlyList<Diagnostic> diagnostics = result["diagnostics"].ToDiagnostics();
            Dictionary<string, string> sources = [];
            foreach (string path in diagnostics.Select(diagnostic => diagnostic.Span.File).Distinct())
            {
                sources[path] = await services.Files.ReadText(path, cancellation) ?? string.Empty;
            }

            DiagnosticReport report = new() { File = file, Diagnostics = diagnostics, Sources = sources, RelativeTo = invocation.WorkingDirectory };
            invocation.Error.WriteLine(services.Tooling.Diagnostics.Render(report, invocation.Format));
        }

        return (int)ExitCode.Failure;
    }

    private async ValueTask<int> Attach(CommandInvocation invocation, IIpcClient client, string id, CancellationToken cancellation = default)
    {
        ILogPrinter printer = new LogPrinter(services.Json);
        TaskCompletionSource ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool live = false;
        List<JsonObject> early = [];
        client.Notified += (method, parameters) =>
        {
            if (method == "log" && parameters["entry"] is JsonObject entry)
            {
                lock (early)
                {
                    if (live)
                    {
                        printer.PrintOnce(invocation.Output, entry, invocation.Format);
                    }
                    else
                    {
                        early.Add(entry);
                    }
                }
            }
            else if (method == "status" && parameters["instance"]?["status"]?.GetValue<string>() is "stopped" or "failed")
            {
                ended.TrySetResult();
            }
        };
        await client.Call("logs.subscribe", new JsonObject { ["target"] = id }, cancellation);
        JsonNode? history = await client.Call("logs.read", new JsonObject { ["target"] = id, ["count"] = 1000 }, cancellation);
        lock (early)
        {
            foreach (JsonNode? entry in history?["entries"]?.AsArray() ?? [])
            {
                printer.PrintOnce(invocation.Output, entry!.AsObject(), invocation.Format);
            }

            foreach (JsonObject entry in early)
            {
                printer.PrintOnce(invocation.Output, entry, invocation.Format);
            }

            live = true;
        }

        JsonObject? current = await Find(client, id, cancellation);
        if (current?["status"]?.GetValue<string>() is "stopped" or "failed")
        {
            ended.TrySetResult();
        }

        await ended.Task.WaitAsync(cancellation);
        await Task.Delay(50, cancellation);
        current = await Find(client, id, cancellation);
        return Math.Clamp(current?["exitCode"]?.GetValue<int>() ?? 0, 0, 255);
    }

    private async ValueTask<JsonObject?> Find(IIpcClient client, string id, CancellationToken cancellation = default)
    {
        JsonNode? list = await client.Call("list", null, cancellation);
        return list?["instances"]?.AsArray().Select(node => node!.AsObject()).FirstOrDefault(instance => instance["id"]?.GetValue<string>() == id);
    }
}
