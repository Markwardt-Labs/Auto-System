namespace Markwardt.ControlScript;

/// <summary>
/// Converts runtime records to the JSON shapes of the protocol.
/// </summary>
internal interface IIpcEncoder
{
    /// <summary>
    /// Encodes a log entry as in the documented log entry shape, marked untrusted.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The JSON object.</returns>
    JsonObject Log(LogEntry entry);

    /// <summary>
    /// Encodes an instance row.
    /// </summary>
    /// <param name="info">The instance.</param>
    /// <returns>The JSON object.</returns>
    JsonObject Instance(InstanceInfo info);

    /// <summary>
    /// Encodes a diagnostics report in the diagnostics format of <c>ctrl check --json</c>.
    /// </summary>
    /// <param name="report">The report.</param>
    /// <returns>The JSON object.</returns>
    JsonObject Diagnostics(DiagnosticReport report);

    /// <summary>
    /// Encodes the outcome of one test.
    /// </summary>
    /// <param name="outcome">The outcome.</param>
    /// <returns>The JSON object.</returns>
    JsonObject Test(TestOutcome outcome);

    /// <summary>
    /// Encodes a script value as JSON, or as its description when it has no JSON form.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The JSON.</returns>
    JsonNode? Value(ScriptValue value);

    /// <summary>
    /// Encodes a reload report.
    /// </summary>
    /// <param name="report">The report.</param>
    /// <returns>The JSON object.</returns>
    JsonObject Reload(ReloadReport report);
}

/// <inheritdoc />
internal sealed class IpcEncoder(IDiagnosticRenderer diagnostics, IJsonFormat json) : IIpcEncoder
{
    /// <inheritdoc />
    public JsonObject Log(LogEntry entry)
    {
        JsonNode? data = entry.Data is { } value && value is not NullValue ? Value(value) : null;
        return new()
        {
            ["time"] = entry.Time.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            ["sequence"] = entry.Sequence,
            ["instance"] = entry.Instance,
            ["level"] = entry.Level.ToLowerInvariant(),
            ["message"] = entry.Message,
            ["kind"] = entry.Kind,
            ["file"] = entry.File,
            ["line"] = entry.Line,
            ["column"] = entry.Column,
            ["stack"] = new JsonArray([.. entry.StackTrace.Select(frame => (JsonNode?)JsonValue.Create(frame))]),
            ["data"] = data,
            ["untrusted"] = true,
        };
    }

    /// <inheritdoc />
    public JsonObject Instance(InstanceInfo info)
        => new()
        {
            ["id"] = info.Id,
            ["name"] = info.Name,
            ["file"] = info.File,
            ["description"] = info.Description,
            ["status"] = info.Status,
            ["startedAt"] = info.StartedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            ["windows"] = info.Windows,
            ["exitCode"] = info.ExitCode,
        };

    /// <inheritdoc />
    public JsonObject Diagnostics(DiagnosticReport report)
        => JsonNode.Parse(diagnostics.Render(report, OutputFormat.Json))!.AsObject();

    /// <inheritdoc />
    public JsonObject Test(TestOutcome outcome)
        => new()
        {
            ["name"] = outcome.Name,
            ["passed"] = outcome.Passed,
            ["kind"] = outcome.Kind,
            ["message"] = outcome.Message,
            ["location"] = outcome.Location,
            ["screenshot"] = outcome.Screenshot,
            ["screenshots"] = new JsonArray([.. outcome.Screenshots.Select(path => (JsonNode?)JsonValue.Create(path))]),
            ["durationMs"] = (long)outcome.Duration.TotalMilliseconds,
            ["untrusted"] = outcome.Message is not null,
        };

    /// <inheritdoc />
    public JsonNode? Value(ScriptValue value)
    {
        try
        {
            return JsonNode.Parse(json.Serialize(value));
        }
        catch (Exception exception) when (exception is ScriptException or JsonException)
        {
            return JsonValue.Create(value.Describe());
        }
    }

    /// <inheritdoc />
    public JsonObject Reload(ReloadReport report)
        => new()
        {
            ["applied"] = report.Applied,
            ["rejectedReason"] = report.RejectedReason,
            ["waitingForApproval"] = report.WaitingForApproval,
            ["diagnostics"] = new JsonArray([.. report.Diagnostics.Select(diagnostic => (JsonNode?)new JsonObject
            {
                ["code"] = diagnostic.Code,
                ["severity"] = diagnostic.Severity == DiagnosticSeverity.Error ? "error" : "warning",
                ["message"] = diagnostic.Message,
                ["file"] = diagnostic.Span.File,
                ["line"] = diagnostic.Span.Line,
                ["column"] = diagnostic.Span.Column,
            })]),
            ["entitiesAdded"] = Strings(report.EntitiesAdded),
            ["entitiesRemoved"] = Strings(report.EntitiesRemoved),
            ["statesKept"] = Strings(report.StatesKept),
            ["statesNew"] = Strings(report.StatesNew),
            ["statesDropped"] = Strings(report.StatesDropped),
            ["statesReset"] = new JsonArray([.. report.StatesReset.Select(reset => (JsonNode?)new JsonObject { ["name"] = reset.Name, ["reason"] = reset.Reason })]),
            ["functionsChanged"] = Strings(report.FunctionsChanged),
            ["windowsRebuilt"] = Strings(report.WindowsRebuilt),
            ["warnings"] = Strings(report.Warnings),
        };

    private JsonArray Strings(IEnumerable<string> values)
        => new([.. values.Select(value => (JsonNode?)JsonValue.Create(value))]);
}
