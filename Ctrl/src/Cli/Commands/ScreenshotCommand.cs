namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl screenshot</c>: renders a window of an instance to a PNG.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class ScreenshotCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "screenshot",
        Usage = "screenshot <id-or-name> [--window <Name>] [-o <file.png>]",
        Summary = "Renders a window to a PNG and prints the path",
        MinimumPositionals = 1,
        MaximumPositionals = 1,
        Flags =
        [
            new() { Name = "window", TakesValue = true, Description = "the window to render" },
            new() { Name = "output", Short = 'o', TakesValue = true, Description = "where to write the PNG" },
        ],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        string? output = invocation.Arguments.Value("output") is { } path ? invocation.Resolve(path) : null;
        await using IIpcClient client = await services.Runtime.Existing(invocation, cancellation);
        JsonNode? result = await client.Call("screenshot", new JsonObject { ["target"] = invocation.Arguments.Positionals[0], ["window"] = invocation.Arguments.Value("window"), ["path"] = output }, cancellation);
        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, result);
        }
        else
        {
            invocation.Output.WriteLine(result?["path"]?.GetValue<string>() ?? string.Empty);
        }

        return (int)ExitCode.Success;
    }
}
