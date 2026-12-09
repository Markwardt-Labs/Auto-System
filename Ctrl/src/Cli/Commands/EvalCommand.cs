namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl eval</c>: evaluates an expression or statements in an instance or a throwaway instance.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class EvalCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "eval",
        Usage = "eval <code> [--instance <id>] [--allow <Permission>,...]",
        Summary = "Evaluates code and prints the result as JSON",
        MinimumPositionals = 1,
        MaximumPositionals = 1,
        Flags =
        [
            new() { Name = "instance", TakesValue = true, Description = "evaluate in the top-level scope of this instance" },
            new() { Name = "allow", TakesValue = true, Repeatable = true, Description = "permissions for a throwaway instance" },
            new() { Name = "headless", Description = "start a headless runtime when none is running" },
        ],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        await using IIpcClient client = await services.Runtime.Start(invocation, cancellation);
        JsonObject parameters = new()
        {
            ["code"] = invocation.Arguments.Positionals[0],
            ["instance"] = invocation.Arguments.Value("instance"),
            ["allow"] = new JsonArray([.. invocation.Arguments.Values("allow").SelectMany(value => value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Select(value => (JsonNode?)JsonValue.Create(value))]),
        };
        JsonNode? result = await client.Call("eval", parameters, cancellation);
        JsonNode? value = result?["value"];
        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, new JsonObject { ["value"] = value?.DeepClone(), ["untrusted"] = true });
        }
        else
        {
            invocation.Output.WriteLine(services.Json.Text(value).Untrusted());
        }

        return (int)ExitCode.Success;
    }
}
