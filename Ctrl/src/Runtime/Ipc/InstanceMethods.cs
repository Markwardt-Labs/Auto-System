namespace Markwardt.ControlScript;

/// <summary>
/// The methods that start, list, stop, reload, evaluate in and call instances, run tests and handle trust requests, and the shutdown of the runtime.
/// </summary>
/// <param name="gateway">The instance gateway.</param>
/// <param name="lifetime">The runtime lifetime.</param>
/// <param name="encoder">The encoder of results.</param>
internal sealed class InstanceMethods(IInstanceGateway gateway, IRuntimeLifetime lifetime, IIpcEncoder encoder) : IIpcMethodGroup
{
    /// <inheritdoc />
    public void Register(IIpcMethodTable table)
    {
        table.Register("run", Run);
        table.Register("list", List);
        table.Register("stop", Stop);
        table.Register("reload", Reload);
        table.Register("eval", Eval);
        table.Register("call", Call);
        table.Register("test", Test);
        table.Register("trust", Trust);
        table.Register("shutdown", Shutdown);
    }

    private async ValueTask<JsonNode?> Run(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        RunRequest run = new()
        {
            File = request.Parameters.RequiredString("file"),
            Arguments = request.Parameters.Strings("args"),
            Name = request.Parameters.OptionalString("name"),
            Wait = request.Parameters.Flag("wait"),
            WorkingDirectory = request.Parameters.OptionalString("cwd"),
        };
        RunOutcome outcome = await gateway.Run(run, cancellation);
        if (outcome.Diagnostics.Count > 0)
        {
            DiagnosticReport report = new() { File = run.File, Diagnostics = outcome.Diagnostics };
            return new JsonObject { ["id"] = null, ["diagnostics"] = encoder.Diagnostics(report)["diagnostics"]!.DeepClone() };
        }

        if (outcome.Usage is not null)
        {
            return new JsonObject { ["id"] = null, ["usage"] = outcome.Usage };
        }

        if (outcome.Refusal is not null)
        {
            string kind = outcome.RefusalCode == 77 ? "PermissionError" : outcome.RefusalCode == 64 ? "ValueError" : "NotFoundError";
            throw new IpcException(outcome.RefusalCode == 64 ? IpcErrorCode.InvalidParams : IpcErrorCode.ApplicationError, outcome.Refusal, kind) { Details = new JsonObject { ["exitCode"] = outcome.RefusalCode } };
        }

        JsonObject result = new() { ["id"] = outcome.Id };
        if (outcome.ExitCode is int exitCode)
        {
            result["exitCode"] = exitCode;
            result["result"] = outcome.Result;
            result["error"] = outcome.Error;
        }

        return result;
    }

    private async ValueTask<JsonNode?> List(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
        => new JsonObject { ["instances"] = new JsonArray([.. (await gateway.List(cancellation)).Select(info => (JsonNode?)encoder.Instance(info))]) };

    private async ValueTask<JsonNode?> Stop(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        bool all = request.Parameters.Flag("all");
        string? target = request.Parameters.OptionalString("target");
        if (!all && target is null)
        {
            throw new IpcException(IpcErrorCode.InvalidParams, "Give a target or all", "ValueError");
        }

        IReadOnlyList<string> stopped = await gateway.Stop(target, all, cancellation);
        return new JsonObject { ["stopped"] = new JsonArray([.. stopped.Select(id => (JsonNode?)JsonValue.Create(id))]) };
    }

    private async ValueTask<JsonNode?> Reload(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
        => await gateway.Reload(request.Parameters.RequiredString("target"), cancellation);

    private async ValueTask<JsonNode?> Eval(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
        => new JsonObject { ["value"] = await gateway.Eval(request.Parameters.RequiredString("code"), request.Parameters.OptionalString("instance"), request.Parameters.Strings("allow"), cancellation) };

    private async ValueTask<JsonNode?> Call(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
        => new JsonObject { ["value"] = await gateway.Call(request.Parameters.RequiredString("target"), request.Parameters.RequiredString("fn"), request.Parameters.Values("args"), cancellation) };

    private async ValueTask<JsonNode?> Test(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        string file = request.Parameters.RequiredString("file");
        int? milliseconds = request.Parameters.OptionalInteger("timeoutMs");
        TestRunRequest run = new() { File = file, Filter = request.Parameters.OptionalString("filter"), Live = request.Parameters.Flag("live") };
        TestReport report = await gateway.Test(milliseconds is { } limit ? run with { WallTimeout = TimeSpan.FromMilliseconds(limit) } : run, cancellation);
        return new JsonObject
        {
            ["file"] = file,
            ["ok"] = report.Passed,
            ["passed"] = report.Results.Count - report.Failed,
            ["failed"] = report.Failed,
            ["durationMs"] = (long)report.Duration.TotalMilliseconds,
            ["results"] = new JsonArray([.. report.Results.Select(result => (JsonNode?)encoder.Test(result))]),
        };
    }

    private async ValueTask<JsonNode?> Trust(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
        => await gateway.Trust(request.Parameters.OptionalString("action") ?? "request", request.Parameters.OptionalString("path"), cancellation);

    private ValueTask<JsonNode?> Shutdown(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        lifetime.RequestStop();
        return ValueTask.FromResult<JsonNode?>("ok");
    }
}
