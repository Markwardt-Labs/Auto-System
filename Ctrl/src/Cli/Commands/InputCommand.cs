namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl input</c>: sends synthetic input to an instance and prints the changed nodes.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class InputCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "input",
        Usage = "input <id-or-name> <action> ... [--text <displayed text>] [--window <Name>]  (click|doubleclick|rightclick|hover <target>, type <target> <text>, key <Key> [<Modifier>...], scroll <target> <dx> <dy>, select <target> <text>, set <target> <json>)",
        Summary = "Sends synthetic input through the same path as real input",
        MinimumPositionals = 2,
        Flags =
        [
            new() { Name = "window", TakesValue = true, Description = "the window to address" },
            new() { Name = "text", TakesValue = true, Description = "address the node by its displayed text" },
        ],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        IReadOnlyList<string> positionals = invocation.Arguments.Positionals;
        List<string> arguments = [.. positionals.Skip(2)];
        if (invocation.Arguments.Value("text") is { } text && !positionals[1].Equals("key", StringComparison.OrdinalIgnoreCase))
        {
            arguments.Insert(0, text);
        }

        await using IIpcClient client = await services.Runtime.Existing(invocation, cancellation);
        JsonNode? result = await client.Call("input", new JsonObject
        {
            ["target"] = positionals[0],
            ["window"] = invocation.Arguments.Value("window"),
            ["action"] = positionals[1],
            ["arguments"] = new JsonArray([.. arguments.Select(argument => (JsonNode?)JsonValue.Create(argument))]),
        }, cancellation);
        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, result);
        }
        else
        {
            JsonArray changed = result?["changed"]?.AsArray() ?? [];
            string lines = changed.Count == 0 ? "no change" : string.Join('\n', changed.Select(line => line!.GetValue<string>()));
            invocation.Output.WriteLine(changed.Count > 0 ? lines.UntrustedBlock() : lines);
        }

        return (int)ExitCode.Success;
    }
}
