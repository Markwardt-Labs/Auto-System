namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl trust</c>: registers a request for approval, and lists or removes approvals. Nothing is approved from the terminal: the user confirms in the runtime's own dialog.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class TrustCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "trust",
        Usage = "trust <file-or-dir> | trust add <file-or-dir> | trust list | trust remove <hash-or-path>",
        Summary = "Registers a request for approval (the user confirms in the runtime's dialog), lists approvals, or removes them",
        MinimumPositionals = 1,
        MaximumPositionals = 2,
        Flags = [new() { Name = "headless", Description = "start a headless runtime when none is running" }],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        IReadOnlyList<string> positionals = invocation.Arguments.Positionals;
        (string action, string? path) = positionals switch
        {
            ["list"] => ("list", null),
            ["add", string target] => ("request", target),
            ["remove", string target] => ("remove", target),
            [string target] when target is not ("add" or "remove") => ("request", target),
            _ => throw new UsageException("Wrong arguments for trust") { Usage = Spec.Usage },
        };
        if (action == "request")
        {
            path = invocation.Resolve(path!);
        }

        await using IIpcClient client = action == "request" ? await services.Runtime.Start(invocation, cancellation) : await services.Runtime.Existing(invocation, cancellation);
        JsonNode? result = await client.Call("trust", new JsonObject { ["action"] = action, ["path"] = path }, cancellation);
        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, result);
        }
        else
        {
            Print(invocation, action, path, result);
        }

        return action == "request" && result?["approved"]?.GetValue<bool>() != true ? (int)ExitCode.Declined : (int)ExitCode.Success;
    }

    private void Print(CommandInvocation invocation, string action, string? path, JsonNode? result)
    {
        switch (action)
        {
            case "list":
                foreach (JsonNode? record in result?["records"]?.AsArray() ?? [])
                {
                    invocation.Output.WriteLine($"{record!["hash"]} {record["approvedAt"]} {record["path"]}");
                }

                foreach (JsonNode? directory in result?["directories"]?.AsArray() ?? [])
                {
                    invocation.Output.WriteLine($"dir {directory!["path"]} max: {string.Join(",", directory["maximumPermissions"]?.AsArray().Select(permission => permission!.GetValue<string>()) ?? [])}");
                }

                break;
            case "remove":
                invocation.Output.WriteLine($"removed {result?["removed"]} approval(s)");
                break;
            default:
                invocation.Output.WriteLine(result?["approved"]?.GetValue<bool>() == true ? $"approved {path}" : $"requested approval of {path}; confirm it in the runtime's dialog (not approved)");
                break;
        }
    }
}
