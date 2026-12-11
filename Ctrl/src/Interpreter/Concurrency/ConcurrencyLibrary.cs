namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Task</c> namespace (<c>Start</c>, <c>All</c>, <c>First</c>, <c>Select</c>, <c>WithTimeout</c>) and the members of <c>Task</c> handles. <c>Time.Sleep</c> is part of the time library and
/// waits on the injected clock, so a <see cref="VirtualClock"/> drives it as well.
/// </summary>
/// <param name="scheduler">The scheduler.</param>
/// <param name="graph">The reactive graph, which tells whether the caller is inside a binding.</param>
/// <param name="combinators">The combinators.</param>
internal sealed class ConcurrencyLibrary(IInstanceScheduler scheduler, IReactiveGraph graph, ITaskCombinators combinators) : IBuiltinLibrary
{
    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Task";
        registry.Function(owner, "Start(action, ...arguments)", "Calls the action with the arguments as a new concurrent task and returns its Task handle at once. The new task first runs when the calling task next suspends or finishes.", Start);
        registry.FunctionTask(owner, "All(tasks)", "Suspends until all tasks finish and returns their results in order. The first failure cancels the rest and is rethrown.", All, true);
        registry.FunctionTask(owner, "Select(items, action, maximumConcurrency = 4)", "Suspends. Calls the function for every item, with at most that many running at once, and returns the results in order. The first failure cancels the rest and is rethrown.", Select, true);
        registry.FunctionTask(owner, "First(tasks)", "Suspends until the first task finishes successfully, cancels the rest and returns its result. If every task fails the last error is rethrown.", First, true);
        registry.FunctionTask(owner, "WithTimeout(limit, action)", "Runs the action as a task. After the limit it cancels that task and every task it started, and throws TimeoutError.", WithTimeout, true);
        registry.Property(owner, "IsCompleted", "Whether the task has finished, successfully or not.", value => ConditionValue.Of(((TaskHandle)value).IsCompleted));
        registry.Property(owner, "Result", "The result of a finished task; rethrows its error, or throws CancelledError if it was cancelled.", value => ((TaskHandle)value).Result);
        registry.Method(owner, "Cancel()", "Cancels the task and every task it started.", arguments =>
        {
            arguments.Self<TaskHandle>().Cancel();
            return NullValue.Instance;
        });
        registry.Register(new BuiltinFunction
        {
            Owner = owner,
            Name = "Wait",
            Parameters = [],
            Summary = "Suspends until the task finishes, then returns its result, rethrows its error, or throws CancelledError if it was cancelled.",
            IsMethod = true,
            Suspends = true,
            Implementation = async (arguments, cancellation) =>
            {
                graph.EnsureMaySuspend("Wait");
                return await arguments.Self<TaskHandle>().Wait(cancellation);
            },
        });
    }

    private ScriptValue Start(BoundArguments arguments)
    {
        graph.EnsureMayMutate("Task.Start");
        IScriptCallable action = arguments.Callable(0);
        CallArguments call = CallArguments.Of([.. arguments.As<ListValue>(1).Items]);
        return scheduler.Start(token => action.Invoke(call, token), action.Name);
    }

    private async ValueTask<ScriptValue> All(BoundArguments arguments, CancellationToken cancellation = default)
    {
        graph.EnsureMaySuspend("Task.All");
        return await combinators.All(Handles(arguments, 0), cancellation);
    }

    private async ValueTask<ScriptValue> First(BoundArguments arguments, CancellationToken cancellation = default)
    {
        graph.EnsureMaySuspend("Task.First");
        return await combinators.First(Handles(arguments, 0), cancellation);
    }

    private async ValueTask<ScriptValue> Select(BoundArguments arguments, CancellationToken cancellation = default)
    {
        graph.EnsureMaySuspend("Task.Select");
        long concurrency = arguments.Integer(2);
        return await combinators.Select(arguments.As<ListValue>(0).Items, arguments.Callable(1), (int)Math.Clamp(concurrency, 0, int.MaxValue), cancellation);
    }

    private async ValueTask<ScriptValue> WithTimeout(BoundArguments arguments, CancellationToken cancellation = default)
    {
        graph.EnsureMaySuspend("Task.WithTimeout");
        return await combinators.WithTimeout(arguments.As<DurationValue>(0).ToTimeSpan(), arguments.Callable(1), cancellation);
    }

    private IReadOnlyList<TaskHandle> Handles(BoundArguments arguments, int index)
    {
        List<TaskHandle> handles = [];
        foreach (ScriptValue item in arguments.As<ListValue>(index).Items)
        {
            handles.Add(item as TaskHandle ?? throw ScriptException.TypeError($"{arguments.Function.QualifiedName} takes a list of Task handles but the list holds a {item.TypeName}"));
        }

        return handles;
    }
}
