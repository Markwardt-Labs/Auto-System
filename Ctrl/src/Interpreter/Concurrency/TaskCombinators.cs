namespace Markwardt.ControlScript;

/// <summary>
/// The structured-concurrency operations behind <c>Task.All</c>, <c>Task.First</c>, <c>Task.Select</c> and <c>Task.WithTimeout</c>. Tasks cancelled by an operation are always waited for
/// before it returns or throws, so their <c>finally</c> blocks have run by then.
/// </summary>
internal interface ITaskCombinators
{
    /// <summary>
    /// Waits for every task and returns their results in order; the first failure cancels the rest and is rethrown.
    /// </summary>
    /// <param name="tasks">The tasks.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The results.</returns>
    ValueTask<ListValue> All(IReadOnlyList<TaskHandle> tasks, CancellationToken cancellation = default);

    /// <summary>
    /// Waits for the first task that succeeds, cancels the rest and returns its result. Failures do not end the race; when all fail the last error is rethrown.
    /// </summary>
    /// <param name="tasks">The tasks.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The winning result.</returns>
    ValueTask<ScriptValue> First(IReadOnlyList<TaskHandle> tasks, CancellationToken cancellation = default);

    /// <summary>
    /// Calls the action for every item with a limit on concurrency and returns the results in order; the first failure cancels the rest and is rethrown.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <param name="action">The action, called with the item and its index.</param>
    /// <param name="maximumConcurrency">The most calls running at once.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The results.</returns>
    ValueTask<ListValue> Select(IReadOnlyList<ScriptValue> items, IScriptCallable action, int maximumConcurrency = 4, CancellationToken cancellation = default);

    /// <summary>
    /// Runs the action as a task; after the limit the task and every task it started are cancelled and a <c>TimeoutError</c> is thrown.
    /// </summary>
    /// <param name="limit">The time allowed.</param>
    /// <param name="action">The action.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The result of the action.</returns>
    ValueTask<ScriptValue> WithTimeout(TimeSpan limit, IScriptCallable action, CancellationToken cancellation = default);
}

/// <summary>
/// The default combinators.
/// </summary>
/// <param name="scheduler">The scheduler that runs the tasks.</param>
/// <param name="clock">The clock that measures timeouts.</param>
internal sealed class TaskCombinators(IInstanceScheduler scheduler, IClock clock) : ITaskCombinators
{
    /// <inheritdoc />
    public async ValueTask<ListValue> All(IReadOnlyList<TaskHandle> tasks, CancellationToken cancellation = default)
    {
        TaskWatcher watcher = new();
        foreach (TaskHandle task in tasks)
        {
            watcher.Watch(task);
        }

        int finished = 0;
        while (finished < tasks.Count)
        {
            TaskHandle done = await watcher.Next(cancellation);
            finished++;
            if (done.State != TaskState.Succeeded)
            {
                await Abort(watcher, tasks, tasks.Count - finished);
                done.GetResult();
            }
        }

        return ListValue.Of(tasks.Select(task => task.GetResult()));
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue> First(IReadOnlyList<TaskHandle> tasks, CancellationToken cancellation = default)
    {
        if (tasks.Count == 0)
        {
            throw ScriptException.ValueError("Task.First needs at least one task");
        }

        TaskWatcher watcher = new();
        foreach (TaskHandle task in tasks)
        {
            watcher.Watch(task);
        }

        TaskHandle? last = null;
        for (int finished = 1; finished <= tasks.Count; finished++)
        {
            TaskHandle done = await watcher.Next(cancellation);
            if (done.State == TaskState.Succeeded)
            {
                await Abort(watcher, tasks, tasks.Count - finished);
                return done.GetResult();
            }

            last = done;
        }

        return last!.GetResult();
    }

    /// <inheritdoc />
    public async ValueTask<ListValue> Select(IReadOnlyList<ScriptValue> items, IScriptCallable action, int maximumConcurrency = 4, CancellationToken cancellation = default)
    {
        if (maximumConcurrency < 1)
        {
            throw ScriptException.ValueError("maximumConcurrency must be at least 1");
        }

        TaskWatcher watcher = new();
        TaskHandle?[] started = new TaskHandle?[items.Count];
        int next = 0;
        int running = 0;
        int finished = 0;
        while (finished < items.Count)
        {
            while (running < maximumConcurrency && next < items.Count)
            {
                int index = next++;
                ScriptValue item = items[index];
                TaskHandle task = scheduler.Start(token => action.InvokeCallback([item, new IntegerValue(index)], token), $"select {index}");
                started[index] = task;
                watcher.Watch(task);
                running++;
            }

            TaskHandle done = await watcher.Next(cancellation);
            running--;
            finished++;
            if (done.State != TaskState.Succeeded)
            {
                await Abort(watcher, started.OfType<TaskHandle>().ToList(), running);
                done.GetResult();
            }
        }

        return ListValue.Of(started.Select(task => task!.GetResult()));
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue> WithTimeout(TimeSpan limit, IScriptCallable action, CancellationToken cancellation = default)
    {
        TaskHandle work = scheduler.Start(token => action.Invoke(CallArguments.Empty, token), "timeout action");
        TaskHandle timer = scheduler.Start(
            async token =>
            {
                await clock.Sleep(limit, token);
                return NullValue.Instance;
            },
            "timeout timer");
        TaskWatcher watcher = new();
        watcher.Watch(work);
        watcher.Watch(timer);
        TaskHandle first = await watcher.Next(cancellation);
        if (ReferenceEquals(first, work) || (work.IsCompleted && work.State != TaskState.Cancelled))
        {
            timer.Cancel();
            return work.GetResult();
        }

        work.Cancel();
        await watcher.Next();
        throw ScriptException.TimeoutError($"The operation did not finish within {DurationValue.FromTimeSpan(limit).Describe()}");
    }

    private async ValueTask Abort(ITaskWatcher watcher, IReadOnlyList<TaskHandle> tasks, int outstanding)
    {
        foreach (TaskHandle task in tasks.Where(task => !task.IsCompleted))
        {
            task.Cancel();
        }

        for (int index = 0; index < outstanding; index++)
        {
            await watcher.Next();
        }
    }
}
