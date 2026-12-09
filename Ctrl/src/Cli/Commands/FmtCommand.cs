namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl fmt</c>: rewrites files to canonical form, changing only the lines that must change.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class FmtCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "fmt",
        Usage = "fmt <file>... [--check] [--stdout]",
        Summary = "Rewrites files to canonical form",
        MinimumPositionals = 1,
        Flags =
        [
            new() { Name = "check", Description = "only report whether a change is needed" },
            new() { Name = "stdout", Description = "print the result instead of writing" },
        ],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        bool check = invocation.Arguments.Has("check");
        bool toOutput = invocation.Arguments.Has("stdout");
        if (toOutput && invocation.Arguments.Positionals.Count != 1)
        {
            throw new UsageException("--stdout takes exactly one file") { Usage = Spec.Usage };
        }

        int exit = (int)ExitCode.Success;
        JsonArray files = [];
        List<string> lines = [];
        foreach (string argument in invocation.Arguments.Positionals)
        {
            string path = invocation.Resolve(argument);
            string? text = await services.Files.ReadText(path, cancellation);
            if (text is null)
            {
                invocation.Error.WriteLine($"cannot read {path}");
                exit = (int)ExitCode.Failure;
                continue;
            }

            FormatResult result = services.Formatter.Format(path, text);
            if (!result.Succeeded)
            {
                DiagnosticReport report = new() { File = path, Diagnostics = result.Diagnostics, Sources = new Dictionary<string, string> { [path] = text }, RelativeTo = invocation.WorkingDirectory };
                invocation.Error.WriteLine(services.Tooling.Diagnostics.Render(report, invocation.Format == OutputFormat.Json ? OutputFormat.Compact : invocation.Format));
                files.Add(new JsonObject { ["file"] = path, ["changed"] = false, ["succeeded"] = false });
                exit = (int)ExitCode.Failure;
                continue;
            }

            if (toOutput)
            {
                invocation.Output.Write(result.Text);
                return exit;
            }

            files.Add(new JsonObject { ["file"] = path, ["changed"] = result.Changed, ["succeeded"] = true });
            if (!result.Changed)
            {
                continue;
            }

            if (check)
            {
                lines.Add(invocation.Format == OutputFormat.Human ? $"{path} would be reformatted" : path);
                exit = (int)ExitCode.Failure;
            }
            else
            {
                await services.Tooling.Committer.Commit(new Dictionary<string, string> { [path] = result.Text }, cancellation);
                lines.Add($"formatted {path}");
            }
        }

        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, new JsonObject { ["ok"] = exit == 0, ["files"] = files });
        }
        else
        {
            if (lines.Count > 0)
            {
                invocation.Output.WriteLine(string.Join('\n', lines));
            }
            else if (exit == 0)
            {
                invocation.Output.WriteLine("ok");
            }
        }

        return exit;
    }
}
