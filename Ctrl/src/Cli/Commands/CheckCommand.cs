namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl check</c>: parses and analyzes files and their imports without running anything.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class CheckCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "check",
        Usage = "check <file>... [--format human|compact|json]",
        Summary = "Parses and analyzes files and their imports and prints diagnostics",
        MinimumPositionals = 1,
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        List<DiagnosticReport> reports = [];
        foreach (string file in invocation.Arguments.Positionals)
        {
            reports.Add(await services.Checker.Check(invocation.Resolve(file), invocation.WorkingDirectory, cancellation));
        }

        if (invocation.Format == OutputFormat.Json)
        {
            if (reports.Count == 1)
            {
                invocation.Output.WriteLine(services.Tooling.Diagnostics.Render(reports[0], OutputFormat.Json));
            }
            else
            {
                JsonArray array = new([.. reports.Select(report => (JsonNode?)JsonNode.Parse(services.Tooling.Diagnostics.Render(report, OutputFormat.Json)))]);
                services.Json.Indented(invocation.Output, array);
            }
        }
        else
        {
            List<string> blocks = [.. reports.Where(report => report.Diagnostics.Count > 0).Select(report => services.Tooling.Diagnostics.Render(report, invocation.Format))];
            invocation.Output.WriteLine(blocks.Count == 0 ? "ok" : string.Join('\n', blocks));
        }

        return reports.All(report => report.Ok) ? (int)ExitCode.Success : (int)ExitCode.Failure;
    }
}
