namespace Markwardt.ControlScript;

/// <summary>
/// A <c>timer</c> entity: wraps a timer controller, runs the body of the current definition at each tick and answers <c>Start()</c>, <c>Stop()</c> and the reactive <c>IsRunning</c>.
/// </summary>
internal sealed class TimerEntity : IEntityRuntime
{
    /// <summary>
    /// Creates a timer entity that is not yet running.
    /// </summary>
    /// <param name="context">The hosting instance.</param>
    /// <param name="definition">The definition, whose interval and body are used.</param>
    /// <param name="interval">The evaluated interval.</param>
    /// <param name="current">Finds the current definition of the timer by name, so a reload takes effect at the next tick.</param>
    public TimerEntity(IEntityContext context, TimerDefinition definition, TimeSpan interval, Func<string, TimerDefinition?> current)
    {
        this.context = context;
        Definition = definition;
        Interval = interval;
        this.current = current;
        Controller = new ITimerController.Factory(context.Scheduler, context.Clock, context.Graph).Create(new TimerOptions { Name = definition.Name, Interval = interval, Repeats = definition.Syntax.Mode == TimerMode.Every, Paused = definition.Syntax.IsPaused }, Tick);
    }

    private readonly IEntityContext context;
    private readonly Func<string, TimerDefinition?> current;
    private readonly IEntityFunctions functions = new EntityFunctions();

    /// <summary>
    /// Gets the definition the timer was created from.
    /// </summary>
    public TimerDefinition Definition { get; }

    /// <summary>
    /// Gets the interval the timer runs at.
    /// </summary>
    public TimeSpan Interval { get; }

    /// <summary>
    /// Gets the controller that does the timing.
    /// </summary>
    public ITimerController Controller { get; }

    /// <inheritdoc />
    public string Kind => "Timer";

    /// <inheritdoc />
    public string Name => Definition.Name;

    /// <inheritdoc />
    public bool IsRunning => Controller.IsRunning;

    /// <inheritdoc />
    public ScriptValue GetMember(string name)
        => name switch
        {
            "Start" => functions.Create("Start", Controller.Start),
            "Stop" => functions.Create("Stop", Controller.Stop),
            "IsRunning" => ConditionValue.Of(Controller.IsRunning),
            _ => throw ScriptException.ReferenceError($"The timer {Name} has no member '{name}'; it has Start, Stop and IsRunning"),
        };

    /// <inheritdoc />
    public void Launch()
        => Controller.Launch();

    /// <inheritdoc />
    public ValueTask Stop(CancellationToken cancellation = default)
    {
        Controller.Stop();
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public void Dispose()
        => Controller.Dispose();

    private async ValueTask Tick(CancellationToken cancellation = default)
    {
        TimerDefinition definition = current(Name) ?? Definition;
        using IDisposable scope = context.Enter();
        await context.Evaluator.Run(definition.Syntax.Body, definition.Scope, $"timer {Name}", cancellation);
    }
}
