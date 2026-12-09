namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl call</c>: calls a public function of an instance, or of a throwaway instance of a file.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class CallCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "call",
        Usage = "call <instance-or-file> <function> [args...]",
        Summary = "Calls a public function and prints the result as JSON; arguments are JSON, a bare word is a string",
        MinimumPositionals = 2,
        Flags = [new() { Name = "headless", Description = "start a headless runtime when none is running" }],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        IReadOnlyList<string> positionals = invocation.Arguments.Positionals;
        string target = positionals[0].EndsWith(".ctrl", StringComparison.Ordinal) || File.Exists(invocation.Resolve(positionals[0])) ? invocation.Resolve(positionals[0]) : positionals[0];
        JsonArray arguments = new([.. positionals.Skip(2).Select(Argument)]);
        await using IIpcClient client = await services.Runtime.Start(invocation, cancellation);
        JsonNode? result = await client.Call("call", new JsonObject { ["target"] = target, ["fn"] = positionals[1], ["args"] = arguments }, cancellation);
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

    private JsonNode? Argument(string text)
    {
        try
        {
            return JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            return JsonValue.Create(text);
        }
    }
}
