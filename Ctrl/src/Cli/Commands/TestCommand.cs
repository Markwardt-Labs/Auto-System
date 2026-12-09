namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl test</c>: runs the <c>test</c> entities of a file, each in a fresh headless instance.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class TestCommand(ICliServices services) : ICommand
{
    private readonly Regex durationPattern = new(@"^(\d+(?:\.\d+)?)(ms|s|m|h)?$", RegexOptions.Compiled);

    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "test",
        Usage = "test <file> [--filter <Name>] [--live] [--timeout <duration>] [--json]",
        Summary = "Runs the file's tests and prints one result per test; exits 1 when any fails",
        MinimumPositionals = 1,
        MaximumPositionals = 1,
        Flags =
        [
            new() { Name = "filter", TakesValue = true, Description = "run only the tests whose name equals or contains this text (* matches any text)" },
            new() { Name = "live", Description = "let the tests reach the real machine instead of failing with PermissionError unless stubbed" },
            new() { Name = "timeout", TakesValue = true, Description = "the real time one test may take, such as 500ms, 30s or 5m (default 60s)" },
            new() { Name = "headless", Description = "start a headless runtime when none is running" },
        ],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        TimeSpan? timeout = ParseTimeout(invocation.Arguments.Value("timeout"));
        await using IIpcClient client = await services.Runtime.Start(invocation, cancellation);
        JsonObject parameters = new()
        {
            ["file"] = invocation.Resolve(invocation.Arguments.Positionals[0]),
            ["filter"] = invocation.Arguments.Value("filter"),
            ["live"] = invocation.Arguments.Has("live"),
        };
        if (timeout is { } limit)
        {
            parameters["timeoutMs"] = (long)limit.TotalMilliseconds;
        }

        JsonNode? result = await client.Call("test", parameters, cancellation);
        bool ok = result?["ok"]?.GetValue<bool>() == true;
        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, result);
            return ok ? (int)ExitCode.Success : (int)ExitCode.Failure;
        }

        JsonArray results = result?["results"]?.AsArray() ?? [];
        int failed = 0;
        foreach (JsonNode? node in results)
        {
            string duration = Duration(node!["durationMs"]);
            if (node["passed"]!.GetValue<bool>())
            {
                if (invocation.Format == OutputFormat.Human)
                {
                    invocation.Output.WriteLine($"pass {node["name"]}{duration}");
                }

                continue;
            }

            failed++;
            string message = Text(node["message"]) ?? "failed";
            string kind = Text(node["kind"]) is { } name && name is not ("AssertionError" or "UnhandledError" or "StartError") ? $"{name}: " : string.Empty;
            string location = Text(node["location"]) is { } where ? $" ({where})" : string.Empty;
            string screenshot = Text(node["screenshot"]) is { } first ? $" screenshot: {first}" : string.Empty;
            invocation.Output.WriteLine($"FAIL {node["name"]}{duration}: {(kind + message).Untrusted()}{location}{screenshot}");
            foreach (JsonNode? shot in (node["screenshots"]?.AsArray() ?? []).Skip(1))
            {
                invocation.Output.WriteLine($"  screenshot: {shot!.GetValue<string>()}");
            }
        }

        string total = $"{results.Count} test{(results.Count == 1 ? string.Empty : "s")}";
        string time = Duration(result?["durationMs"]);
        invocation.Output.WriteLine(ok ? $"ok {total}{time}" : $"{failed} of {results.Count} failed{time}");
        return ok ? (int)ExitCode.Success : (int)ExitCode.Failure;
    }

    private string? Text(JsonNode? node)
        => node?.GetValueKind() == JsonValueKind.String ? node.GetValue<string>() : null;

    private string Duration(JsonNode? milliseconds)
        => milliseconds is null ? string.Empty : $" ({milliseconds.GetValue<long>()} ms)";

    private TimeSpan? ParseTimeout(string? text)
    {
        if (text is null)
        {
            return null;
        }

        Match match = durationPattern.Match(text);
        if (!match.Success)
        {
            throw new UsageException($"'{text}' is not a duration; use 500ms, 30s, 5m or 1h") { Usage = Spec.Usage };
        }

        double amount = double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        return match.Groups[2].Value switch
        {
            "ms" => TimeSpan.FromMilliseconds(amount),
            "m" => TimeSpan.FromMinutes(amount),
            "h" => TimeSpan.FromHours(amount),
            _ => TimeSpan.FromSeconds(amount),
        };
    }
}
