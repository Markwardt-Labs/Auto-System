namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Runtime</c> namespace and the <c>Instance</c> handle: starting, finding and talking to other scripts, with the permission checks and ceilings that govern children.
/// </summary>
/// <param name="run">The run whose scripts see the library.</param>
internal sealed class RuntimeLibrary(InstanceRun run) : IBuiltinLibrary, IDisposable
{
    private readonly IValueCopier copier = new ValueCopier();
    private readonly Dictionary<IInstance, InstanceHandle> handles = new(ReferenceEqualityComparer.Instance);
    private readonly RecordType failureRecord = new("InstanceFailure",
    [
        new RecordField { Name = "ExitCode", Type = ScriptType.FromName("Integer")! },
        new RecordField { Name = "Result", Type = ScriptType.Any },
        new RecordField { Name = "Error", Type = ScriptType.Any },
    ]);

    private InstanceServices Services => run.Services;

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Runtime";
        registry.Register(failureRecord);
        Property(registry, owner, "CurrentInstance", "The current Instance.", () => Handle(run.Instance));
        Property(registry, owner, "ParentInstance", "The instance that started this one, or null.", () => run.Instance.Parent is IInstance parent ? Handle(parent) : NullValue.Instance);
        Property(registry, owner, "File", "Absolute, normalized path of the module being executed.", () => new TextValue(run.File));
        Property(registry, owner, "Directory", "Absolute, normalized path of the directory of the module being executed.", () => new TextValue(Path.GetDirectoryName(run.File) ?? "/"));
        Property(registry, owner, "Version", "Runtime version string.", () => new TextValue(typeof(RuntimeLibrary).Assembly.GetName().Version?.ToString(3) ?? "0.0.0"));
        Property(registry, owner, "ProcessId", "The id of the runtime process, which owns every window and child process of every script.", () => new IntegerValue(Environment.ProcessId));
        Property(registry, owner, "IsTest", "True while a test entity runs.", () => ConditionValue.Of(run.Request.IsTest));
        registry.FunctionSlot(owner, "SetResult(value)", "Sets the instance's result without ending it or choosing an exit code. A JSON-compatible value.", arguments =>
        {
            run.Result = copier.Copy(arguments[0]);
            return NullValue.Instance;
        });
        registry.FunctionTask(owner, "Start(file, arguments = [], name = null, detached = false, maximumRestarts = 0, restartDelay = 5Seconds)", "Starts a script and returns its Instance without waiting. Needs RunScripts. A child stops with its parent unless detached. The child's permissions are the intersection of the parent's and its own.", Start, false, "RunScripts");
        registry.FunctionTask(owner, "Execute(file, arguments = [])", "Suspends. Runs a script to completion and returns its result. Throws ProcessError if the child failed. Needs RunScripts.", Execute, true, "RunScripts");
        registry.FunctionSlot(owner, "Instances()", "List of running instances. Needs RunScripts.", arguments =>
        {
            Require("Runtime.Instances");
            return ListValue.Of(Services.Manager.Instances.Where(instance => instance.Status is InstanceStatus.Starting or InstanceStatus.Running or InstanceStatus.Stopping).Select(Handle));
        }, "RunScripts");
        registry.FunctionSlot(owner, "FindInstance(identifierOrName)", "One instance or null. Needs RunScripts.", arguments =>
        {
            Require("Runtime.FindInstance");
            return Services.Manager.Find(arguments.Text(0)) is IInstance found ? Handle(found) : NullValue.Instance;
        }, "RunScripts");
        RegisterInstance(registry);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (InstanceHandle handle in handles.Values)
        {
            handle.Dispose();
        }

        handles.Clear();
    }

    private void Property(IBuiltinRegistry registry, string owner, string name, string summary, Func<ScriptValue> getter)
        => registry.Register(new BuiltinProperty { Owner = owner, Name = name, Summary = summary, IsStatic = true, Getter = _ => getter() });

    private InstanceHandle Handle(IInstance instance)
    {
        lock (handles)
        {
            if (!handles.TryGetValue(instance, out InstanceHandle? handle))
            {
                handle = new InstanceHandle(instance, run.Graph, run.Scheduler);
                handles[instance] = handle;
            }

            return handle;
        }
    }

    private void Require(string operation)
        => run.Context.Permissions.Require("RunScripts", operation);

    private IInstance Target(BoundArguments arguments, string operation, bool callableOnly)
    {
        Require(operation);
        IInstance target = arguments.Self<InstanceHandle>().Instance;
        if (callableOnly && !ReferenceEquals(target.Parent, run.Instance) && !target.IsCallable)
        {
            throw ScriptException.PermissionError($"{operation} only works on instances this one started or whose application declares Callable: true");
        }

        return target;
    }

    private StartRequest Request(string file, IReadOnlyList<string> arguments, string? name, bool detached, int maximumRestarts, TimeSpan restartDelay)
        => new()
        {
            File = Path.GetFullPath(file, Path.GetDirectoryName(run.File) ?? "/"),
            Arguments = arguments,
            Name = name,
            Parent = run.Instance,
            Detached = detached,
            Headless = run.IsHeadless,
            Ceiling = Services.Permissions.Effective(run.Context.Permissions),
            StartedBy = $"script {run.Instance.Id}",
            MaximumRestarts = maximumRestarts,
            RestartDelay = restartDelay,
        };

    private IReadOnlyList<string> Texts(ScriptValue value)
        => value is ListValue list ? [.. list.Items.Select(item => item.ToText())] : throw ScriptException.TypeError("The arguments must be a list");

    private async ValueTask<IInstance> StartChild(StartRequest request, CancellationToken cancellation = default)
    {
        try
        {
            return await Services.Manager.Start(request, cancellation);
        }
        catch (InstanceStartException exception)
        {
            throw exception.Failure switch
            {
                InstanceStartFailure.NotFound => ScriptException.NotFoundError(exception.Message),
                InstanceStartFailure.ApprovalDeclined => ScriptException.PermissionError(exception.Message),
                InstanceStartFailure.Diagnostics => ScriptException.ParseError(exception.Message),
                InstanceStartFailure.LimitExceeded => ScriptException.ValueError(exception.Message),
                _ => ScriptException.ProcessError(exception.Message),
            };
        }
    }

    private async ValueTask<ScriptValue> Start(BoundArguments arguments, CancellationToken cancellation = default)
    {
        Require("Runtime.Start");
        run.Graph.EnsureMayMutate("Runtime.Start");
        long restarts = arguments.Integer(4);
        TimeSpan delay = arguments.As<DurationValue>(5).ToTimeSpan();
        if (restarts is < 0 or > 10)
        {
            throw ScriptException.ValueError("maximumRestarts is at most 10");
        }

        if (restarts > 0 && delay < TimeSpan.FromSeconds(1))
        {
            throw ScriptException.ValueError("restartDelay is at least 1 second");
        }

        IInstance child = await StartChild(Request(arguments.Text(0), Texts(arguments[1]), arguments.OptionalText(2), arguments.Condition(3), (int)restarts, delay), cancellation);
        return Handle(child);
    }

    private async ValueTask<ScriptValue> Execute(BoundArguments arguments, CancellationToken cancellation = default)
    {
        Require("Runtime.Execute");
        run.Graph.EnsureMaySuspend("Runtime.Execute");
        IInstance child = await StartChild(Request(arguments.Text(0), Texts(arguments[1]), null, false, 0, TimeSpan.FromSeconds(5)), cancellation);
        InstanceOutcome outcome = await child.Wait(cancellation);
        if (outcome.Status == InstanceStatus.Failed || outcome.ExitCode != 0)
        {
            RecordValue data = new(failureRecord, [new IntegerValue(outcome.ExitCode), outcome.Result ?? NullValue.Instance, (ScriptValue?)outcome.Error ?? NullValue.Instance]);
            throw ScriptException.ProcessError($"{Path.GetFileName(child.File)} failed with exit code {outcome.ExitCode}{(outcome.Error is null ? string.Empty : ": " + outcome.Error.Message)}", data);
        }

        return outcome.Result ?? NullValue.Instance;
    }

    private void RegisterInstance(IBuiltinRegistry registry)
    {
        string type = "Instance";
        registry.Property(type, "Status", "The InstanceStatus; reactive, so a binding that reads it updates when it changes.", value => ((InstanceHandle)value).Status);
        InstanceProperty(registry, "Identifier", "The identifier of the instance.", instance => new TextValue(instance.Id));
        InstanceProperty(registry, "Name", "The name of the instance.", instance => new TextValue(instance.Name));
        InstanceProperty(registry, "File", "The absolute path of the entry file.", instance => new TextValue(instance.File));
        InstanceProperty(registry, "Result", "The result of the instance, or null.", instance => instance.Result ?? NullValue.Instance);
        InstanceProperty(registry, "ExitCode", "The exit code once the instance ended, or null.", instance => instance.ExitCode is int code ? new IntegerValue(code) : NullValue.Instance);
        InstanceProperty(registry, "Error", "The error that ended the instance, or null.", instance => (ScriptValue?)instance.Error ?? NullValue.Instance);
        InstanceProperty(registry, "RestartCount", "How many times the instance was started again after failing.", instance => new IntegerValue(instance.RestartCount));
        registry.MethodTaskSlot(type, "Send(value)", "Delivers a value to the on Message handlers of a callable instance.", (arguments, cancellation) =>
        {
            IInstance target = Target(arguments, "Instance.Send", true);
            ScriptValue message = copier.Copy(arguments[0]);
            _ = Task.Run(async () =>
            {
                try
                {
                    await target.Send(message);
                }
                catch (Exception exception) when (exception is ScriptException or OperationCanceledException)
                {
                }
            });
            return ValueTask.FromResult<Slot>(NullValue.Instance);
        });
        registry.Register(Method(type, "Call(functionName, ...arguments)", "Calls a public function of a callable instance.", false, async (arguments, cancellation) =>
        {
            IInstance target = Target(arguments, "Instance.Call", true);
            IReadOnlyList<ScriptValue> values = [.. arguments.As<ListValue>(1).Items.Select(copier.Copy)];
            return copier.Copy(await target.Call(arguments.Text(0), values, cancellation));
        }));
        registry.MethodTaskSlot(type, "Logs(count = 100)", "The newest log entries as LogEntry records.", async (arguments, cancellation) =>
        {
            IInstance target = Target(arguments, "Instance.Logs", true);
            IReadOnlyList<LogEntry> entries = await target.Logs((int)Math.Clamp(arguments.Integer(0), 0, 10_000), cancellation);
            return ListValue.Of(entries.Select(Entry));
        });
        registry.MethodSlot(type, "FollowLogs()", "A Stream of new LogEntry records.", arguments => FollowLogs(Target(arguments, "Instance.FollowLogs", true)));
        registry.Register(Method(type, "Stop()", "Stops the instance.", false, async (arguments, cancellation) =>
        {
            await Target(arguments, "Instance.Stop", true).Stop(cancellation);
            return NullValue.Instance;
        }));
        registry.Register(Method(type, "Restart()", "Stops the instance and starts it again.", false, async (arguments, cancellation) =>
        {
            await Target(arguments, "Instance.Restart", true).Restart(cancellation);
            return NullValue.Instance;
        }));
        registry.Register(Method(type, "Reload()", "Reloads the file of the instance and returns whether the reload was applied.", false, async (arguments, cancellation) =>
        {
            ReloadReport report = await Target(arguments, "Instance.Reload", false).Reload(cancellation);
            return MapValue.Of([new("Applied", ConditionValue.Of(report.Applied)), new("Reason", report.RejectedReason)]);
        }));
        registry.Register(Method(type, "Wait()", "Suspends until the instance ended, then returns its result.", true, async (arguments, cancellation) =>
        {
            run.Graph.EnsureMaySuspend("Instance.Wait");
            InstanceOutcome outcome = await Target(arguments, "Instance.Wait", false).Wait(cancellation);
            return outcome.Result ?? NullValue.Instance;
        }));
    }

    private void InstanceProperty(IBuiltinRegistry registry, string name, string summary, Func<IInstance, ScriptValue> read)
        => registry.Property("Instance", name, summary, value =>
        {
            Require($"Instance.{name}");
            return read(((InstanceHandle)value).Instance);
        });

    private BuiltinFunction Method(string type, string signature, string summary, bool suspends, Func<BoundArguments, CancellationToken, ValueTask<ScriptValue>> body)
    {
        (string name, IReadOnlyList<BuiltinParameter> parameters) = signature.ParseSignature();
        return new BuiltinFunction { Owner = type, Name = name, Parameters = parameters, Summary = summary, IsMethod = true, Suspends = suspends, Implementation = body };
    }

    private ScriptValue Entry(LogEntry entry)
        => new RecordValue(HostRecords.LogEntryRecord,
        [
            new IntegerValue(entry.Time.ToUnixTimeMilliseconds()),
            new TextValue(entry.Instance),
            BuiltinEnumerations.LogLevel.Find(entry.Level) ?? BuiltinEnumerations.LogLevel.Member("Information"),
            new TextValue(entry.Message),
            entry.Kind,
            entry.File,
            entry.Line is int line ? new IntegerValue(line) : NullValue.Instance,
            entry.Column is int column ? new IntegerValue(column) : NullValue.Instance,
            ListValue.Of(entry.StackTrace.Select(frame => new TextValue(frame))),
            entry.Data ?? NullValue.Instance,
        ]);

    private ScriptValue FollowLogs(IInstance target)
    {
        Channel<ScriptValue> channel = Channel.CreateUnbounded<ScriptValue>();
        IDisposable subscription = target.SubscribeLogs(entry => channel.Writer.TryWrite(Entry(entry)));
        void OnChanged(IInstance changed)
        {
            if (changed.Status is InstanceStatus.Stopped or InstanceStatus.Failed)
            {
                channel.Writer.TryComplete();
            }
        }

        target.Changed += OnChanged;
        if (target.Status is InstanceStatus.Stopped or InstanceStatus.Failed)
        {
            channel.Writer.TryComplete();
        }

        return new StreamHandle(
            async cancellation =>
            {
                try
                {
                    return await channel.Reader.ReadAsync(cancellation);
                }
                catch (ChannelClosedException)
                {
                    return null;
                }
            },
            () =>
            {
                subscription.Dispose();
                target.Changed -= OnChanged;
                return ValueTask.CompletedTask;
            });
    }
}
