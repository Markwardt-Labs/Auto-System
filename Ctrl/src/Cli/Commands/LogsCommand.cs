namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl logs</c>: prints the log of an instance, and follows it with <c>-f</c>.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class LogsCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "logs",
        Usage = "logs <id-or-name> [-f] [--json] [-n <count>]",
        Summary = "Prints the instance log; -f follows it",
        MinimumPositionals = 1,
        MaximumPositionals = 1,
        Flags =
        [
            new() { Name = "follow", Short = 'f', Description = "keep printing new entries until the instance ends" },
            new() { Name = "count", Short = 'n', TakesValue = true, Description = "how many recent entries (default 100)" },
        ],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        int count = 100;
        if (invocation.Arguments.Value("count") is { } text && (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count) || count < 1))
        {
            throw new UsageException($"'{text}' is not a positive count") { Usage = Spec.Usage };
        }

        string target = invocation.Arguments.Positionals[0];
        await using IIpcClient client = await services.Runtime.Existing(invocation, cancellation);
        ILogPrinter printer = new LogPrinter(services.Json);
        TaskCompletionSource ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool follow = invocation.Arguments.Has("follow");
        if (follow)
        {
            client.Notified += (method, parameters) =>
            {
                if (method == "log" && parameters["entry"] is JsonObject entry)
                {
                    printer.PrintOnce(invocation.Output, entry, invocation.Format);
                }
                else if (method == "status" && parameters["instance"]?["status"]?.GetValue<string>() is "stopped" or "failed")
                {
                    ended.TrySetResult();
                }
            };
            await client.Call("logs.subscribe", new JsonObject { ["target"] = target }, cancellation);
        }

        JsonNode? history = await client.Call("logs.read", new JsonObject { ["target"] = target, ["count"] = count }, cancellation);
        foreach (JsonNode? entry in history?["entries"]?.AsArray() ?? [])
        {
            printer.PrintOnce(invocation.Output, entry!.AsObject(), invocation.Format);
        }

        if (follow)
        {
            try
            {
                await Task.WhenAny(ended.Task, client.Closed).WaitAsync(cancellation);
            }
            catch (OperationCanceledException)
            {
            }
        }

        return (int)ExitCode.Success;
    }
}
