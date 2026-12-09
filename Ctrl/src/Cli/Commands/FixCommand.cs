namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl fix</c>: applies every unambiguous suggested fix from the diagnostics.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class FixCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "fix",
        Usage = "fix <file> [--dry-run]",
        Summary = "Applies every unambiguous suggested fix, repeating until none remain",
        MinimumPositionals = 1,
        MaximumPositionals = 1,
        Flags = [new() { Name = "dry-run", Description = "list the fixes instead of writing" }],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        string path = invocation.Resolve(invocation.Arguments.Positionals[0]);
        string? text = await services.Files.ReadText(path, cancellation);
        if (text is null)
        {
            invocation.Error.WriteLine($"cannot read {path}");
            return (int)ExitCode.Failure;
        }

        bool dryRun = invocation.Arguments.Has("dry-run");
        FixResult result = await services.Tooling.Fixer.Fix(path, text, cancellation);
        string diff = result.Changed ? services.Tooling.Edits.Diff(path, text, result.Text) : string.Empty;
        if (result.Changed && !dryRun)
        {
            await services.Tooling.Committer.Commit(new Dictionary<string, string> { [path] = result.Text }, cancellation);
        }

        DiagnosticReport remaining = new() { File = path, Diagnostics = result.Remaining, Sources = new Dictionary<string, string> { [path] = result.Text }, RelativeTo = invocation.WorkingDirectory };
        if (invocation.Format == OutputFormat.Json)
        {
            JsonObject json = new()
            {
                ["file"] = path,
                ["changed"] = result.Changed,
                ["dryRun"] = dryRun,
                ["applied"] = new JsonArray([.. result.Applied.Select(applied => (JsonNode?)new JsonObject { ["code"] = applied.Code, ["description"] = applied.Description, ["line"] = applied.Span.Line, ["column"] = applied.Span.Column })]),
                ["diff"] = dryRun ? diff : null,
                ["remaining"] = JsonNode.Parse(services.Tooling.Diagnostics.Render(remaining, OutputFormat.Json)),
            };
            services.Json.Indented(invocation.Output, json);
        }
        else
        {
            foreach (AppliedFix applied in result.Applied)
            {
                invocation.Output.WriteLine($"{(dryRun ? "would fix" : "fixed")} {applied.Code} {applied.Span.Line}:{applied.Span.Column} {applied.Description}");
            }

            if (dryRun && diff.Length > 0 && invocation.Format == OutputFormat.Human)
            {
                invocation.Output.Write(diff.EndsWith('\n') ? diff : diff + "\n");
            }

            if (result.Remaining.Count > 0)
            {
                invocation.Output.WriteLine(services.Tooling.Diagnostics.Render(remaining, invocation.Format));
            }
            else if (!result.Changed)
            {
                invocation.Output.WriteLine("ok");
            }
        }

        return result.Remaining.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error) ? (int)ExitCode.Failure : (int)ExitCode.Success;
    }
}
