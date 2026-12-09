#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the runtime runs on

namespace Markwardt.ControlScript;

/// <summary>
/// The gateway on the runtime's instance manager.
/// </summary>
/// <param name="manager">The instance manager.</param>
/// <param name="encoder">The encoder of results.</param>
/// <param name="json">The Json format.</param>
/// <param name="folders">The runtime folders.</param>
/// <param name="locations">The runtime locations.</param>
/// <param name="calls">Builds the script calls, or <see langword="null" /> for the default.</param>
/// <param name="tests">Runs the <c>test</c> entities of a file, or <see langword="null" /> for the default runner.</param>
internal sealed class InstanceManagerGateway(IInstanceManager manager, IIpcEncoder encoder, IJsonFormat json, IRuntimeFolders folders, IRuntimeLocations locations, IScriptCallBuilder? calls = null, ITestRunner? tests = null) : IInstanceGateway
{
    private readonly IScriptCallBuilder callBuilder = calls ?? new ScriptCallBuilder();
    private readonly UnixFileMode privateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private int screenshotCounter;

    /// <inheritdoc />
    public async ValueTask<RunOutcome> Run(RunRequest request, CancellationToken cancellation = default)
    {
        IInstance instance;
        try
        {
            instance = await manager.Start(new StartRequest { File = request.File, Arguments = request.Arguments, Name = request.Name, Headless = manager.IsHeadless, WorkingDirectory = request.WorkingDirectory, StartedBy = "cli" }, cancellation);
        }
        catch (InstanceStartException failure)
        {
            return failure.Existing is not null
                ? await Finish(failure.Existing, request.Wait, cancellation)
                : failure.Failure switch
                {
                    InstanceStartFailure.Diagnostics => new() { Diagnostics = failure.Diagnostics },
                    InstanceStartFailure.ApprovalDeclined => new() { Refusal = failure.Message, RefusalCode = 77 },
                    _ => new() { Refusal = failure.Message, RefusalCode = 1 },
                };
        }

        return await Finish(instance, request.Wait, cancellation);
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<InstanceInfo>> List(CancellationToken cancellation = default)
        => ValueTask.FromResult<IReadOnlyList<InstanceInfo>>([.. manager.Instances.Select(Describe)]);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<string>> Stop(string? target, bool all, CancellationToken cancellation = default)
    {
        IReadOnlyList<IInstance> matches = all ? [.. manager.Instances.Where(IsAlive)] : manager.FindAll(target ?? string.Empty);
        if (matches.Count == 0 && !all)
        {
            throw ScriptException.NotFoundError($"No instance matches '{target}'");
        }

        foreach (IInstance instance in matches)
        {
            await instance.Stop(cancellation);
        }

        return [.. matches.Select(instance => instance.Id)];
    }

    /// <inheritdoc />
    public async ValueTask<JsonNode> Reload(string target, CancellationToken cancellation = default)
        => encoder.Reload(await Require(target).Reload(cancellation));

    /// <inheritdoc />
    public async ValueTask<JsonNode?> Eval(string code, string? instance, IReadOnlyList<string> allow, CancellationToken cancellation = default)
    {
        if (instance is not null)
        {
            return encoder.Value(await Require(instance).Evaluate(code, cancellation));
        }

        return await Throwaway("application\n  KeepAlive: true\n", "eval", new HashSet<string>(allow), async started => encoder.Value(await started.Evaluate(code, cancellation)), cancellation);
    }

    /// <inheritdoc />
    public async ValueTask<JsonNode?> Call(string target, string function, IReadOnlyList<JsonNode?> arguments, CancellationToken cancellation = default)
    {
        List<ScriptValue> values = [.. arguments.Select(argument => json.Parse(argument?.ToJsonString() ?? "null"))];
        IInstance? existing = manager.Find(target);
        if (existing is not null)
        {
            return encoder.Value(await existing.Call(function, values, cancellation));
        }

        if (!File.Exists(target))
        {
            throw ScriptException.NotFoundError($"No instance or file matches '{target}'");
        }

        string expression = callBuilder.Build(function, arguments);
        string imported = Path.GetFullPath(target).Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
        return await Throwaway($"application\n  KeepAlive: true\n\nimport \"{imported}\"\n", "call", null, async started => encoder.Value(await started.Evaluate(expression, cancellation)), cancellation);
    }

    /// <inheritdoc />
    public async ValueTask<string> Inspect(string target, string? window, bool state, CancellationToken cancellation = default)
    {
        IInstance instance = Require(target);
        StringBuilder builder = new();
        if (instance.Ui is { } ui)
        {
            builder.Append(await ui.Outline(FindWindow(instance, window), null, cancellation));
        }
        else if (window is not null)
        {
            throw ScriptException.NotFoundError($"The instance {instance.Id} has no windows");
        }

        if (state)
        {
            InstanceInspection inspection = await instance.Inspect(cancellation);
            foreach (InstanceStateInfo item in inspection.States)
            {
                builder.Append(item.Name).Append(" = ").Append(item.IsSecret ? "***" : item.Value).Append('\n');
            }

            foreach (InstanceEntityInfo entity in inspection.Entities)
            {
                builder.Append(entity.Kind.ToLowerInvariant()).Append(' ').Append(entity.Name).Append(entity.IsRunning ? " running" : " stopped").Append('\n');
            }

            foreach (string warning in inspection.Warnings)
            {
                builder.Append("warning: ").Append(warning).Append('\n');
            }
        }

        return builder.ToString().TrimEnd('\n');
    }

    /// <inheritdoc />
    public async ValueTask<string> Screenshot(string target, string? window, string? path, CancellationToken cancellation = default)
    {
        IInstance instance = Require(target);
        IUiInspector ui = instance.Ui ?? throw ScriptException.NotFoundError($"The instance {instance.Id} has no windows");
        ReadOnlyMemory<byte> png = await ui.Screenshot(FindWindow(instance, window), cancellation);
        string output = path is null ? Path.Combine(folders.CacheHome, "ctrl", "screenshots", $"{instance.Id}-{Interlocked.Increment(ref screenshotCounter)}.png") : Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!, privateMode);
        await File.WriteAllBytesAsync(output, png, cancellation);
        File.SetUnixFileMode(output, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return output;
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<string>> Input(InputRequest request, CancellationToken cancellation = default)
    {
        IInstance instance = Require(request.Instance);
        IUiInspector ui = instance.Ui ?? throw ScriptException.NotFoundError($"The instance {instance.Id} has no windows");
        IWindowInstance? window = FindWindow(instance, request.Window);
        string before = await ui.Outline(window, null, cancellation);
        await ui.Input(window, request.Action, cancellation);
        string after = await ui.Outline(window, null, cancellation);
        HashSet<string> known = [.. before.Split('\n')];
        return [.. after.Split('\n').Where(line => line.Length > 0 && !known.Contains(line))];
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<LogEntry>> ReadLogs(string target, int count, CancellationToken cancellation = default)
    {
        IInstance instance = Require(target);
        return [.. (await instance.Logs(count, cancellation)).Where(entry => entry.Time >= instance.StartedAt)];
    }

    /// <inheritdoc />
    public IDisposable SubscribeLogs(string target, Action<LogEntry> onLog, Action<InstanceInfo> onStatus)
    {
        IInstance instance = Require(target);
        Action<IInstance> changed = changedInstance => onStatus(Describe(changedInstance));
        instance.Changed += changed;
        IDisposable subscription = instance.SubscribeLogs(onLog);
        return new ActionDisposable(() =>
        {
            instance.Changed -= changed;
            subscription.Dispose();
        });
    }

    /// <inheritdoc />
    public async ValueTask<TestReport> Test(TestRunRequest request, CancellationToken cancellation = default)
    {
        string full = Path.GetFullPath(request.File);
        try
        {
            if (!await manager.Trust.Add(full, cancellation))
            {
                throw new IpcException(IpcErrorCode.ApplicationError, $"{full} is not trusted and was not approved, so its tests did not run", "PermissionError");
            }
        }
        catch (InstanceStartException failure)
        {
            throw new IpcException(IpcErrorCode.ApplicationError, failure.Message, failure.Failure == InstanceStartFailure.NotFound ? "NotFoundError" : "ValueError");
        }

        string screenshots = Path.Combine(folders.CacheHome, "ctrl", "test-screenshots");
        Directory.CreateDirectory(screenshots, privateMode);
        string run = Path.Combine(screenshots, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Environment.ProcessId}-{Interlocked.Increment(ref screenshotCounter)}");
        await using WindowHostProvider hosts = new();
        ITestRunner runner = tests ?? new TestRunnerFactory().Create(hosts, run);
        try
        {
            return await runner.Run(request with { File = full, ScreenshotDirectory = request.ScreenshotDirectory ?? run }, cancellation);
        }
        catch (InstanceStartException failure)
        {
            string kind = failure.Failure switch
            {
                InstanceStartFailure.ApprovalDeclined => "PermissionError",
                InstanceStartFailure.NotFound => "NotFoundError",
                _ => "ValueError",
            };
            throw new IpcException(IpcErrorCode.ApplicationError, failure.Message, kind);
        }
        catch (ScriptException failure)
        {
            throw new IpcException(IpcErrorCode.ApplicationError, failure.Message, failure.Error.Kind.Name);
        }
    }

    /// <inheritdoc />
    public async ValueTask<JsonNode> Trust(string action, string? path, CancellationToken cancellation = default)
    {
        ITrustService trust = manager.Trust;
        switch (action)
        {
            case "list":
                return new JsonObject
                {
                    ["records"] = new JsonArray([.. trust.List().Select(record => (JsonNode?)new JsonObject
                    {
                        ["hash"] = record.Hash,
                        ["path"] = record.Path,
                        ["approvedAt"] = record.ApprovedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                        ["permissions"] = record.Permissions is null ? null : new JsonArray([.. record.Permissions.Select(permission => (JsonNode?)JsonValue.Create(permission))]),
                    })]),
                    ["directories"] = new JsonArray([.. trust.Directories().Select(directory => (JsonNode?)new JsonObject
                    {
                        ["path"] = directory.Path,
                        ["maximumPermissions"] = new JsonArray([.. directory.MaximumPermissions.Select(permission => (JsonNode?)JsonValue.Create(permission))]),
                    })]),
                };
            case "request":
                try
                {
                    return new JsonObject { ["requested"] = true, ["approved"] = await trust.Add(Path.GetFullPath(path ?? throw new IpcException(IpcErrorCode.InvalidParams, "A path is required", "ValueError")), cancellation) };
                }
                catch (InstanceStartException failure)
                {
                    throw new IpcException(IpcErrorCode.ApplicationError, failure.Message, failure.Failure == InstanceStartFailure.NotFound ? "NotFoundError" : "ValueError");
                }

            case "remove":
                return new JsonObject { ["removed"] = await trust.Remove(path ?? throw new IpcException(IpcErrorCode.InvalidParams, "A hash or path is required", "ValueError"), cancellation) };
            default:
                throw new IpcException(IpcErrorCode.InvalidParams, $"Unknown trust action '{action}'. Actions: list, request, remove", "ValueError");
        }
    }

    /// <inheritdoc />
    public ValueTask StopAll(CancellationToken cancellation = default)
        => manager.StopAll(cancellation);

    private bool IsAlive(IInstance instance)
        => instance.Status is InstanceStatus.Starting or InstanceStatus.Running or InstanceStatus.Stopping;

    private InstanceInfo Describe(IInstance instance)
        => new()
        {
            Id = instance.Id,
            Name = instance.Name,
            File = instance.File,
            Description = instance.Description,
            Status = instance.Status.ToString().ToLowerInvariant(),
            StartedAt = instance.StartedAt,
            Windows = instance.WindowCount,
            ExitCode = instance.ExitCode,
        };

    private IInstance Require(string target)
        => manager.Find(target) ?? manager.FindAll(target).FirstOrDefault() ?? throw ScriptException.NotFoundError($"No instance matches '{target}'");

    private IWindowInstance? FindWindow(IInstance instance, string? name)
        => name is null ? null : instance.UiRuntime?.Windows.Registry.Windows.FirstOrDefault(window => window.Definition.Name == name) ?? throw ScriptException.NotFoundError($"The instance {instance.Id} has no open window named '{name}'");

    private async ValueTask<RunOutcome> Finish(IInstance instance, bool wait, CancellationToken cancellation = default)
    {
        if (!wait)
        {
            return new() { Id = instance.Id };
        }

        InstanceOutcome outcome = await instance.Wait(cancellation);
        return new()
        {
            Id = instance.Id,
            ExitCode = outcome.ExitCode,
            Result = outcome.Result is null ? null : encoder.Value(outcome.Result),
            Error = outcome.Error is null ? null : outcome.Error.ToText(),
        };
    }

    private async ValueTask<IInstance> StartOrThrow(StartRequest request, CancellationToken cancellation = default)
    {
        try
        {
            return await manager.Start(request, cancellation);
        }
        catch (InstanceStartException failure)
        {
            string kind = failure.Failure switch
            {
                InstanceStartFailure.ApprovalDeclined => "PermissionError",
                InstanceStartFailure.NotFound => "NotFoundError",
                _ => "ValueError",
            };
            throw new IpcException(IpcErrorCode.ApplicationError, failure.Message, kind);
        }
    }

    private async ValueTask<JsonNode?> Throwaway(string content, string name, IReadOnlySet<string>? permissions, Func<IInstance, ValueTask<JsonNode?>> use, CancellationToken cancellation = default)
    {
        string directory = Path.Combine(locations.StateDirectory, "eval");
        Directory.CreateDirectory(directory, privateMode);
        string file = Path.Combine(directory, $"{Guid.NewGuid():N}.ctrl");
        await File.WriteAllTextAsync(file, content, cancellation);
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        try
        {
            IInstance started = await StartOrThrow(new StartRequest { File = file, Name = name, Headless = manager.IsHeadless, Allow = permissions, Ceiling = permissions, StartedBy = name, Detached = true }, cancellation);
            try
            {
                return await use(started);
            }
            finally
            {
                await started.Stop(CancellationToken.None);
            }
        }
        finally
        {
            File.Delete(file);
        }
    }
}
