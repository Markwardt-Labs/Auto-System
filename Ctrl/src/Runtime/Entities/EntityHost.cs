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
    /// Does everything of <see cref="Swap"/> that can fail, without changing what runs: evaluates the intervals, creates the new entities and gives the program's entity names their members.
    /// </summary>
    /// <param name="program">The new program.</param>
    /// <param name="cancellation">Cancels the evaluation of intervals.</param>
    /// <returns>The stage, to be given to <see cref="Commit"/> or <see cref="Discard"/>.</returns>
    ValueTask<EntityStage> Stage(IScriptProgram program, CancellationToken cancellation = default);

    /// <summary>
    /// Puts staged entities into effect. A failure to start one is reported and does not stop the others.
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <returns>What was added and removed.</returns>
    EntityChanges Commit(EntityStage stage);

    /// <summary>
    /// Releases staged entities that will not take effect.
    /// </summary>
    /// <param name="stage">The stage.</param>
    void Discard(EntityStage stage);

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

    /// <summary>
    /// Stops only the timers, so that no new tick starts while an instance winds down and takes the time of its stop handlers.
    /// </summary>
    /// <returns>A task completing when they stopped.</returns>
    ValueTask StopTimers();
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
        => Commit(await Stage(program, cancellation));

    /// <inheritdoc />
    public async ValueTask<EntityStage> Stage(IScriptProgram program, CancellationToken cancellation = default)
    {
        Dictionary<string, Definition> incoming = program.Definitions.Where(definition => definition is TimerDefinition or ServiceDefinition or TrayDefinition).GroupBy(definition => definition.Name).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        if (incoming.Values.Count(definition => definition is TimerDefinition) > maximumTimers)
        {
            throw ScriptException.ValueError($"An instance may have at most {maximumTimers} timers");
        }

        EntityStage stage = new() { Program = program, Definitions = incoming };
        try
        {
            foreach (Definition definition in incoming.Values)
            {
                IEntityRuntime? existing = Find(definition.Name) is { } found && found.Kind == definition.KindName ? found : null;
                switch (definition)
                {
                    case TimerDefinition timer:
                        TimeSpan interval = await Interval(program, timer, cancellation);
                        if (existing is not TimerEntity running || running.Interval != interval || running.Definition.Syntax.Mode != timer.Syntax.Mode)
                        {
                            stage.Created[timer.Name] = new TimerEntity(context, timer, interval, name => Current(timers, name));
                        }

                        break;
                    case ServiceDefinition service when existing is null:
                        stage.Created[service.Name] = new ServiceEntity(context, service, await RestartDelay(program, service, cancellation), name => Current(services, name));
                        break;
                    case TrayDefinition tray:
                        stage.Created[tray.Name] = new TrayEntity(context, tray);
                        break;
                }
            }
        }
        catch
        {
            Discard(stage);
            throw;
        }

        AttachMembers(program, stage.Created);
        return stage;
    }

    /// <inheritdoc />
    public EntityChanges Commit(EntityStage stage)
    {
        Handlers.Load(stage.Program);
        List<string> added = [];
        List<string> removed = [];
        foreach (IEntityRuntime entity in Snapshot())
        {
            if (!stage.Definitions.TryGetValue(entity.Name, out Definition? next) || next.KindName != entity.Kind)
            {
                removed.Add($"{entity.Kind} {entity.Name}");
                Remove(entity);
            }
        }

        foreach (Definition definition in stage.Definitions.Values)
        {
            if (!stage.Created.Remove(definition.Name, out IEntityRuntime? created))
            {
                lock (gate)
                {
                    if (definition is TimerDefinition timer)
                    {
                        timers[timer.Name] = timer;
                    }
                    else if (definition is ServiceDefinition service)
                    {
                        services[service.Name] = service;
                    }
                }

                continue;
            }

            IEntityRuntime? replaced = Find(definition.Name);
            bool wasRunning = replaced?.IsRunning == true;
            if (replaced is not null)
            {
                Remove(replaced);
            }
            else
            {
                added.Add($"{definition.KindName} {definition.Name}");
            }

            switch (definition)
            {
                case TimerDefinition timer:
                    Register(created, timer, timers);
                    break;
                case ServiceDefinition service:
                    Register(created, service, services);
                    break;
                default:
                    Register<Definition>(created, definition, null);
                    break;
            }

            try
            {
                if (created is TimerEntity replacement && replaced is not null)
                {
                    if (wasRunning)
                    {
                        replacement.Controller.Start();
                    }
                }
                else
                {
                    created.Launch();
                }
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                context.ReportError($"{definition.KindName} {definition.Name}", exception);
            }
        }

        AttachMembers(stage.Program);
        return new EntityChanges { Added = added, Removed = removed };
    }

    /// <inheritdoc />
    public void Discard(EntityStage stage)
    {
        foreach (IEntityRuntime entity in stage.Created.Values)
        {
            entity.Dispose();
        }

        stage.Created.Clear();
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
    public async ValueTask StopTimers()
    {
        foreach (IEntityRuntime entity in Snapshot().Where(entity => entity is TimerEntity))
        {
            await entity.Stop();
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

    private void AttachMembers(IScriptProgram program, IReadOnlyDictionary<string, IEntityRuntime>? staged = null)
    {
        foreach (Definition definition in program.Definitions)
        {
            if (definition is TimerDefinition or ServiceDefinition or TrayDefinition && definition.Scope.FindLocal(definition.Name)?.Read() is EntityValue entity)
            {
                entity.Members = new EntityProxy(this, definition.KindName, definition.Name, staged);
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
