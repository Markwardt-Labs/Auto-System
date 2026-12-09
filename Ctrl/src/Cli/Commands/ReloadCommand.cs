namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl reload</c>: forces a reload from disk and prints the reload report.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class ReloadCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new() { Name = "reload", Usage = "reload <id-or-name-or-file>", Summary = "Forces a reload from disk and prints the reload report", MinimumPositionals = 1, MaximumPositionals = 1 };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        string target = invocation.Arguments.Positionals[0];
        if (target.EndsWith(".ctrl", StringComparison.Ordinal) || File.Exists(invocation.Resolve(target)))
        {
            target = invocation.Resolve(target);
        }

        await using IIpcClient client = await services.Runtime.Existing(invocation, cancellation);
        JsonNode? report = await client.Call("reload", new JsonObject { ["target"] = target }, cancellation);
        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, report);
        }
        else if (report is JsonObject details)
        {
            PrintReport(invocation, details);
        }

        return report?["applied"]?.GetValue<bool>() == true ? (int)ExitCode.Success : (int)ExitCode.Failure;
    }

    private void PrintReport(CommandInvocation invocation, JsonObject report)
    {
        bool applied = report["applied"]?.GetValue<bool>() == true;
        invocation.Output.WriteLine(applied ? "reloaded" : $"not reloaded: {report["rejectedReason"]?.GetValue<string>() ?? "rejected"}");
        foreach (JsonNode? diagnostic in report["diagnostics"]?.AsArray() ?? [])
        {
            invocation.Output.WriteLine($"{diagnostic!["file"]}:{diagnostic["line"]}:{diagnostic["column"]} {diagnostic["code"]} {diagnostic["message"]}");
        }

        string[] sections = ["entitiesAdded", "entitiesRemoved", "statesKept", "statesNew", "statesDropped", "functionsChanged", "windowsRebuilt"];
        foreach (string section in sections)
        {
            JsonArray items = report[section]?.AsArray() ?? [];
            if (items.Count > 0)
            {
                invocation.Output.WriteLine($"{section}: {string.Join(", ", items.Select(item => item!.GetValue<string>()))}");
            }
        }

        foreach (JsonNode? reset in report["statesReset"]?.AsArray() ?? [])
        {
            invocation.Output.WriteLine($"statesReset: {reset!["name"]} ({reset["reason"]})");
        }

        foreach (JsonNode? warning in report["warnings"]?.AsArray() ?? [])
        {
            invocation.Output.WriteLine($"warning: {warning!.GetValue<string>()}");
        }
    }
}
