namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl storage</c>: reads and manages the saved data of an application on a runtime.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class StorageCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "storage",
        Usage = "storage <application> [list | show <State> | reset <State> | export]",
        Summary = "Reads and manages the saved data of an application, including values kept under rejected",
        MinimumPositionals = 1,
        MaximumPositionals = 3,
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        IReadOnlyList<string> positionals = invocation.Arguments.Positionals;
        string application = positionals[0];
        string action = positionals.Count > 1 ? positionals[1] : "list";
        int expected = action switch
        {
            "show" or "reset" => 3,
            "list" or "export" => positionals.Count == 1 ? 1 : 2,
            _ => -1,
        };
        if (positionals.Count != expected)
        {
            throw new UsageException($"Unknown or incomplete storage action '{action}'") { Usage = Spec.Usage };
        }

        CommandInvocation target = invocation with { Options = invocation.Options with { Runtime = invocation.Options.SharedStorage ? "default" : invocation.Options.Runtime } };
        await using IIpcClient? client = await services.Runtime.Optional(target, cancellation);
        IStoreAdmin admin = client is null ? services.LocalStore(target.Options.Runtime) : new RemoteStoreAdmin(client);
        switch (action)
        {
            case "list":
                return Print(invocation, await admin.StorageList(application, cancellation), List);
            case "show":
                JsonObject shown = await admin.StorageShow(application, positionals[2], cancellation);
                Print(invocation, shown, Show);
                return shown["found"]?.GetValue<bool>() == true || shown["rejected"] is not null ? (int)ExitCode.Success : (int)ExitCode.Failure;
            case "reset":
                bool reset = await admin.StorageReset(application, positionals[2], cancellation);
                invocation.Output.WriteLine(invocation.Format == OutputFormat.Json ? new JsonObject { ["reset"] = reset }.ToJsonString() : reset ? "reset" : "nothing saved");
                return reset ? (int)ExitCode.Success : (int)ExitCode.Failure;
            default:
                services.Json.Indented(invocation.Output, await admin.StorageExport(application, cancellation));
                return (int)ExitCode.Success;
        }
    }

    private int Print(CommandInvocation invocation, JsonObject result, Func<JsonObject, IEnumerable<string>> lines)
    {
        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, result);
        }
        else
        {
            foreach (string line in lines(result))
            {
                int separator = line.IndexOf(" = ", StringComparison.Ordinal);
                invocation.Output.WriteLine(separator < 0 ? line : $"{line[..(separator + 3)]}{line[(separator + 3)..].Untrusted()}");
            }
        }

        return (int)ExitCode.Success;
    }

    private IEnumerable<string> List(JsonObject result)
    {
        foreach (string area in new[] { "states", "rejected", "storage" })
        {
            foreach (JsonNode? name in result[area]?.AsArray() ?? [])
            {
                yield return $"{area} {name!.GetValue<string>()}";
            }
        }
    }

    private IEnumerable<string> Show(JsonObject result)
    {
        string state = result["state"]!.GetValue<string>();
        if (result["found"]?.GetValue<bool>() == true)
        {
            yield return $"{state} = {result["value"]?.ToJsonString() ?? "null"}";
        }

        if (result["rejected"] is { } rejected)
        {
            yield return $"rejected {state} = {rejected.ToJsonString()}";
        }

        if (result["found"]?.GetValue<bool>() != true && result["rejected"] is null)
        {
            yield return $"{state} is not saved";
        }
    }
}
