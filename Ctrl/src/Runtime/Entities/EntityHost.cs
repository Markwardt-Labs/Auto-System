namespace Markwardt.ControlScript;

/// <summary>
/// Owns the timers, services, trays and instance-level handlers of an instance, creates them from the definitions of a program and swaps them when a reload brings a new program.
/// </summary>
internal interface IEntityHost : IDisposable
{
    /// <summary>
    /// Gets the instance-level handlers of the current program.
    /// </summary>
    IHandlerSet Handlers { get; }

    /// <summary>
    /// Creates the entities of the first program and gives each entity name its members. Nothing runs yet.
    /// </summary>
    /// <param name="program">The program.</param>
    /// <param name="cancellation">Cancels the evaluation of intervals.</param>
    /// <returns>A task completing when the entities exist.</returns>
    ValueTask Attach(IScriptProgram program, CancellationToken cancellation = default);

    /// <summary>
    /// Starts what an instance starts with: timers that are not paused, services and trays.
    /// </summary>
    void Launch();

    /// <summary>
    /// Replaces the entities with those of a reloaded program: entities are matched by kind and name, kept ones continue (a timer whose interval changed is recreated in the state it had), new ones start at once and removed ones stop.
    /// </summary>
    /// <param name="program">The new program.</param>
    /// <param name="cancellation">Cancels the evaluation of intervals.</param>
    /// <returns>What was added and removed.</returns>
    ValueTask<EntityChanges> Swap(IScriptProgram program, CancellationToken cancellation = default);

    /// <summary>
    /// Finds a live entity by name.
    /// </summary>
    /// <param name="name">The entity name.</param>
    /// <returns>The entity, or <see langword="null" />.</returns>
    IEntityRuntime? Find(string name);

    /// <summary>
    /// Describes every timer, service and tray.
    /// </summary>
    /// <returns>Their status.</returns>
    IReadOnlyList<InstanceEntityInfo> Describe();

    /// <summary>
    /// Stops every timer, service and tray.
    /// </summary>
    /// <param name="cancellation">Stops waiting for services.</param>
    /// <returns>A task completing when they stopped.</returns>
    ValueTask Stop(CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="context">The hosting instance.</param>
internal sealed class EntityHost(IEntityContext context) : IEntityHost
{
    private readonly Dictionary<string, IEntityRuntime> entities = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TimerDefinition> timers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ServiceDefinition> services = new(StringComparer.Ordinal);
    private readonly Lock gate = new();
    private readonly int maximumTimers = 64;
    private readonly TimeSpan minimumPeriod = TimeSpan.FromMilliseconds(10);
    private readonly TimeSpan minimumRestart = TimeSpan.FromSeconds(1);

    /// <inheritdoc />
    public IHandlerSet Handlers { get; } = new HandlerSet();

    /// <inheritdoc />
    public async ValueTask Attach(IScriptProgram program, CancellationToken cancellation = default)
    {
        Handlers.Load(program);
        foreach (Definition definition in program.Definitions)
        {
            switch (definition)
            {
                case TimerDefinition timer:
                    Register(new TimerEntity(context, timer, await Interval(program, timer, cancellation), name => Current(timers, name)), timer, timers);
                    break;
                case ServiceDefinition service:
                    Register(new ServiceEntity(context, service, await RestartDelay(program, service, cancellation), name => Current(services, name)), service, services);
                    break;
                case TrayDefinition tray:
                    Register(new TrayEntity(context, tray), tray, null);
                    break;
            }
        }

        AttachMembers(program);
    }

    /// <inheritdoc />
    public void Launch()
    {
        foreach (IEntityRuntime entity in Snapshot())
        {
            entity.Launch();
        }
    }

    /// <inheritdoc />
    public async ValueTask<EntityChanges> Swap(IScriptProgram program, CancellationToken cancellation = default)
    {
        Handlers.Load(program);
        Dictionary<string, Definition> incoming = program.Definitions.Where(definition => definition is TimerDefinition or ServiceDefinition or TrayDefinition).GroupBy(definition => definition.Name).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        List<string> added = [];
        List<string> removed = [];
        foreach (IEntityRuntime entity in Snapshot())
        {
            if (!incoming.TryGetValue(entity.Name, out Definition? next) || next.KindName != entity.Kind)
            {
                removed.Add($"{entity.Kind} {entity.Name}");
                Remove(entity);
            }
        }

        foreach (Definition definition in incoming.Values)
        {
            IEntityRuntime? existing = Find(definition.Name);
            switch (definition)
            {
                case TimerDefinition timer:
                    TimeSpan interval = await Interval(program, timer, cancellation);
                    lock (gate)
                    {
                        timers[timer.Name] = timer;
                    }

                    if (existing is TimerEntity running && (running.Interval != interval || running.Definition.Syntax.Mode != timer.Syntax.Mode))
                    {
                        bool wasRunning = running.IsRunning;
                        Remove(running);
                        TimerEntity replacement = new(context, timer, interval, name => Current(timers, name));
                        Register(replacement, timer, timers);
                        if (wasRunning)
                        {
                            replacement.Controller.Start();
                        }
                    }
                    else if (existing is null)
                    {
                        TimerEntity created = new(context, timer, interval, name => Current(timers, name));
                        Register(created, timer, timers);
                        added.Add($"Timer {timer.Name}");
                        created.Launch();
                    }

                    break;
                case ServiceDefinition service:
                    lock (gate)
                    {
                        services[service.Name] = service;
                    }

                    if (existing is null)
                    {
                        ServiceEntity created = new(context, service, await RestartDelay(program, service, cancellation), name => Current(services, name));
                        Register(created, service, services);
                        added.Add($"Service {service.Name}");
                        created.Launch();
                    }

                    break;
                case TrayDefinition tray:
                    if (existing is TrayEntity old)
                    {
                        Remove(old);
                    }
                    else
                    {
                        added.Add($"Tray {tray.Name}");
                    }

                    TrayEntity replacementTray = new(context, tray);
                    Register(replacementTray, tray, null);
                    replacementTray.Launch();
                    break;
            }
        }

        AttachMembers(program);
        return new EntityChanges { Added = added, Removed = removed };
    }

    /// <inheritdoc />
    public IEntityRuntime? Find(string name)
    {
        lock (gate)
        {
            return entities.GetValueOrDefault(name);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<InstanceEntityInfo> Describe()
        => [.. Snapshot().Select(entity => new InstanceEntityInfo { Kind = entity.Kind, Name = entity.Name, IsRunning = entity.IsRunning })];

    /// <inheritdoc />
    public async ValueTask Stop(CancellationToken cancellation = default)
    {
        foreach (IEntityRuntime entity in Snapshot())
        {
            await entity.Stop(cancellation);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (IEntityRuntime entity in Snapshot())
        {
            entity.Dispose();
        }

        lock (gate)
        {
            entities.Clear();
        }
    }

    private List<IEntityRuntime> Snapshot()
    {
        lock (gate)
        {
            return [.. entities.Values];
        }
    }

    private TDefinition? Current<TDefinition>(Dictionary<string, TDefinition> table, string name)
        where TDefinition : Definition
    {
        lock (gate)
        {
            return table.GetValueOrDefault(name);
        }
    }

    private void Register<TDefinition>(IEntityRuntime entity, TDefinition definition, Dictionary<string, TDefinition>? table)
        where TDefinition : Definition
    {
        lock (gate)
        {
            if (entity is TimerEntity && entities.Values.Count(existing => existing is TimerEntity) >= maximumTimers)
            {
                throw ScriptException.ValueError($"An instance may have at most {maximumTimers} timers");
            }

            entities[definition.Name] = entity;
            if (table is not null)
            {
                table[definition.Name] = definition;
            }
        }
    }

    private void Remove(IEntityRuntime entity)
    {
        lock (gate)
        {
            entities.Remove(entity.Name);
            timers.Remove(entity.Name);
            services.Remove(entity.Name);
        }

        entity.Dispose();
    }

    private void AttachMembers(IScriptProgram program)
    {
        foreach (Definition definition in program.Definitions)
        {
            if (definition is TimerDefinition or ServiceDefinition or TrayDefinition && definition.Scope.FindLocal(definition.Name)?.Read() is EntityValue entity)
            {
                entity.Members = new EntityProxy(this, definition.KindName, definition.Name);
            }
        }
    }

    private async ValueTask<TimeSpan> Interval(IScriptProgram program, TimerDefinition timer, CancellationToken cancellation = default)
    {
        ScriptValue value = await program.Evaluator.Evaluate(timer.Syntax.Interval, timer.Scope, null, $"timer {timer.Name}", cancellation);
        TimeSpan interval = value is DurationValue duration ? duration.ToTimeSpan() : throw ScriptException.TypeError($"The interval of timer {timer.Name} must be a Duration but is {value.TypeName}");
        return interval < minimumPeriod ? throw ScriptException.ValueError($"The interval of timer {timer.Name} is at least {minimumPeriod.TotalMilliseconds} milliseconds") : interval;
    }

    private async ValueTask<TimeSpan> RestartDelay(IScriptProgram program, ServiceDefinition service, CancellationToken cancellation = default)
    {
        if (service.Syntax.RestartDelay is null)
        {
            return minimumRestart;
        }

        ScriptValue value = await program.Evaluator.Evaluate(service.Syntax.RestartDelay, service.Scope, null, $"service {service.Name}", cancellation);
        TimeSpan delay = value is DurationValue duration ? duration.ToTimeSpan() : throw ScriptException.TypeError($"The restart delay of service {service.Name} must be a Duration but is {value.TypeName}");
        return delay < minimumRestart ? throw ScriptException.ValueError($"The restart delay of service {service.Name} is at least {minimumRestart.TotalSeconds} second") : delay;
    }
}
