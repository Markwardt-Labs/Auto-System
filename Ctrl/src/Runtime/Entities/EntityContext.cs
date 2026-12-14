namespace Markwardt.ControlScript;

/// <summary>
/// What the entities of an instance need from the instance that hosts them.
/// </summary>
internal interface IEntityContext
{
    /// <summary>
    /// Gets the scheduler of the instance.
    /// </summary>
    IInstanceScheduler Scheduler { get; }

    /// <summary>
    /// Gets the reactive graph of the instance.
    /// </summary>
    IReactiveGraph Graph { get; }

    /// <summary>
    /// Gets the clock that times timers and restarts.
    /// </summary>
    IClock Clock { get; }

    /// <summary>
    /// Gets the tray host, or <see langword="null" /> when the runtime has none.
    /// </summary>
    ITrayHost? Trays { get; }

    /// <summary>
    /// Gets the evaluator of the program that is current: the one a reload swapped in last.
    /// </summary>
    IEvaluator Evaluator { get; }

    /// <summary>
    /// Gets the operations on script values of the running program.
    /// </summary>
    IValueOperations Operations { get; }

    /// <summary>
    /// Makes the instance current (its host context) for the flow of execution until the result is disposed.
    /// </summary>
    /// <returns>The scope that restores the previous state.</returns>
    IDisposable Enter();

    /// <summary>
    /// Starts a root task of the instance with the instance made current for its whole flow.
    /// </summary>
    /// <param name="body">The task body.</param>
    /// <param name="name">The task name.</param>
    /// <returns>The task.</returns>
    TaskHandle StartTask(Func<CancellationToken, ValueTask<ScriptValue>> body, string name);

    /// <summary>
    /// Reports an error that nothing caught: to the <c>on Error</c> handlers when there are any, else to the log.
    /// </summary>
    /// <param name="source">What failed.</param>
    /// <param name="error">The error.</param>
    void ReportError(string source, Exception error);

    /// <summary>
    /// Writes a warning to the instance log.
    /// </summary>
    /// <param name="message">The message.</param>
    void Warn(string message);
}
