namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl stop</c>: stops matching instances.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class StopCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "stop",
        Usage = "stop <id-or-name-or-file> | stop --all",
        Summary = "Stops matching instances",
        MaximumPositionals = 1,
        Flags = [new() { Name = "all", Description = "stop every instance" }],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        bool all = invocation.Arguments.Has("all");
        if (!all && invocation.Arguments.Positionals.Count == 0)
        {
            throw new UsageException("Give an instance or --all") { Usage = Spec.Usage };
        }

        string? target = invocation.Arguments.Positionals.Count > 0 ? invocation.Arguments.Positionals[0] : null;
        if (target is not null && (target.EndsWith(".ctrl", StringComparison.Ordinal) || File.Exists(invocation.Resolve(target))))
        {
            target = invocation.Resolve(target);
        }

        await using IIpcClient client = await services.Runtime.Existing(invocation, cancellation);
        JsonNode? result = await client.Call("stop", new JsonObject { ["target"] = target, ["all"] = all }, cancellation);
        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, result);
        }
        else
        {
            JsonArray stopped = result?["stopped"]?.AsArray() ?? [];
            invocation.Output.WriteLine(stopped.Count == 0 ? "nothing to stop" : string.Join(' ', stopped.Select(id => id!.GetValue<string>())));
        }

        return (int)ExitCode.Success;
    }
}
