namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl inspect</c>: dumps the live windows of an instance and, with <c>--state</c>, its states.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class InspectCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "inspect",
        Usage = "inspect <id-or-name> [--window <Name>] [--state] [--json]",
        Summary = "Dumps the node tree of each window, and with --state the states, timers and services",
        MinimumPositionals = 1,
        MaximumPositionals = 1,
        Flags =
        [
            new() { Name = "window", TakesValue = true, Description = "only this window" },
            new() { Name = "state", Description = "add states, timers and services" },
        ],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        await using IIpcClient client = await services.Runtime.Existing(invocation, cancellation);
        JsonNode? result = await client.Call("inspect", new JsonObject { ["target"] = invocation.Arguments.Positionals[0], ["window"] = invocation.Arguments.Value("window"), ["state"] = invocation.Arguments.Has("state") }, cancellation);
        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, result);
        }
        else
        {
            string outline = result?["outline"]?.GetValue<string>() ?? string.Empty;
            invocation.Output.WriteLine(outline.UntrustedBlock());
        }

        return (int)ExitCode.Success;
    }
}
