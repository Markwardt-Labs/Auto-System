namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl store</c>: reads and edits the machine data store from outside any script, through the runtime when one is running and directly on the store file otherwise.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class StoreCommand(ICliServices services) : ICommand
{
    private readonly TimeSpan pollInterval = TimeSpan.FromMilliseconds(250);

    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "store",
        Usage = "store list [prefix] | get <key> | set <key> <json> | remove <key> | watch [prefix] | export [prefix] | import <file>",
        Summary = "Reads and edits the machine data store",
        MinimumPositionals = 1,
        MaximumPositionals = 3,
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        IReadOnlyList<string> positionals = invocation.Arguments.Positionals;
        string action = positionals[0];
        string[] known = ["list", "get", "set", "remove", "watch", "export", "import"];
        if (!known.Contains(action))
        {
            throw new UsageException($"Unknown store action '{action}'. Actions: {string.Join(", ", known)}") { Usage = Spec.Usage };
        }

        int expected = action switch
        {
            "get" or "remove" or "import" => 2,
            "set" => 3,
            _ => positionals.Count is 1 or 2 ? positionals.Count : 2,
        };
        if (positionals.Count != expected)
        {
            throw new UsageException($"Wrong number of arguments for 'store {action}'") { Usage = Spec.Usage };
        }

        await using IIpcClient? client = await services.Runtime.Optional(invocation, cancellation);
        IStoreAdmin admin = client is null ? services.LocalStore(invocation.Options.Runtime) : new RemoteStoreAdmin(client);
        string prefix = positionals.Count > 1 && action is "list" or "watch" or "export" ? positionals[1] : string.Empty;
        switch (action)
        {
            case "list":
                return await List(invocation, admin, prefix, cancellation);
            case "get":
                return await Get(invocation, admin, positionals[1], cancellation);
            case "set":
                await admin.Set(positionals[1], positionals[2], cancellation);
                invocation.Output.WriteLine(invocation.Format == OutputFormat.Json ? new JsonObject { ["ok"] = true }.ToJsonString() : "ok");
                return (int)ExitCode.Success;
            case "remove":
                bool removed = await admin.Remove(positionals[1], cancellation);
                invocation.Output.WriteLine(invocation.Format == OutputFormat.Json ? new JsonObject { ["removed"] = removed }.ToJsonString() : removed ? "removed" : "not found");
                return removed ? (int)ExitCode.Success : (int)ExitCode.Failure;
            case "watch":
                return await Watch(invocation, client is null ? new PollingStoreListener(admin, prefix, pollInterval) : admin.Watch(prefix), cancellation);
            case "export":
                services.Json.Indented(invocation.Output, await admin.Export(prefix, cancellation));
                return (int)ExitCode.Success;
            default:
                return await Import(invocation, admin, positionals[1], cancellation);
        }
    }

    private async ValueTask<int> List(CommandInvocation invocation, IStoreAdmin admin, string prefix, CancellationToken cancellation = default)
    {
        IReadOnlyList<StoreEntry> entries = await admin.List(prefix, cancellation);
        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, new JsonObject { ["entries"] = new JsonArray([.. entries.Select(entry => (JsonNode?)new JsonObject { ["key"] = entry.Key, ["value"] = JsonNode.Parse(entry.Json) })]) });
        }
        else if (entries.Count > 0)
        {
            invocation.Output.WriteLine(string.Join('\n', entries.Select(entry => $"{entry.Key} = {entry.Json.Untrusted()}")));
        }

        return (int)ExitCode.Success;
    }

    private async ValueTask<int> Get(CommandInvocation invocation, IStoreAdmin admin, string key, CancellationToken cancellation = default)
    {
        StoreEntry? entry = await admin.Get(key, cancellation);
        if (entry is null)
        {
            invocation.Error.WriteLine($"'{key}' is not set");
            return (int)ExitCode.Failure;
        }

        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, new JsonObject { ["key"] = key, ["value"] = JsonNode.Parse(entry.Json), ["untrusted"] = true });
        }
        else
        {
            invocation.Output.WriteLine(entry.Json.Untrusted());
        }

        return (int)ExitCode.Success;
    }

    private async ValueTask<int> Watch(CommandInvocation invocation, IStoreListener listener, CancellationToken cancellation = default)
    {
        using (listener)
        {
            while (await listener.Next(cancellation) is { } change)
            {
                if (invocation.Format == OutputFormat.Json)
                {
                    services.Json.Line(invocation.Output, new JsonObject { ["kind"] = change.Kind, ["key"] = change.Key, ["value"] = change.Json is null ? null : JsonNode.Parse(change.Json), ["writer"] = change.Writer });
                }
                else
                {
                    invocation.Output.WriteLine(change.Json is null ? $"remove {change.Key}" : $"set {change.Key} = {change.Json}");
                }

                await invocation.Output.FlushAsync(cancellation);
            }
        }

        return (int)ExitCode.Success;
    }

    private async ValueTask<int> Import(CommandInvocation invocation, IStoreAdmin admin, string file, CancellationToken cancellation = default)
    {
        string? text = file == "-" ? await invocation.Streams.Input.ReadToEndAsync(cancellation) : await services.Files.ReadText(invocation.Resolve(file), cancellation);
        if (text is null)
        {
            invocation.Error.WriteLine($"cannot read {file}");
            return (int)ExitCode.Failure;
        }

        JsonObject values;
        try
        {
            values = JsonNode.Parse(text) as JsonObject ?? throw new JsonException("the file must hold one JSON object of key to value");
        }
        catch (JsonException exception)
        {
            invocation.Error.WriteLine($"{file} is not an export: {exception.Message}");
            return (int)ExitCode.Failure;
        }

        int count = await admin.Import(values, cancellation);
        invocation.Output.WriteLine(invocation.Format == OutputFormat.Json ? new JsonObject { ["imported"] = count }.ToJsonString() : $"imported {count} key{(count == 1 ? string.Empty : "s")}");
        return (int)ExitCode.Success;
    }
}
