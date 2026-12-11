namespace Markwardt.ControlScript;

/// <summary>
/// Controls the time of the instance under test: it moves the virtual clock and waits for conditions that depend on the work time lets happen.
/// </summary>
internal interface ITimeAutomation
{
    /// <summary>
    /// Moves the virtual clock forward, resuming every timer and sleeper that falls due in order, and lets the windows react.
    /// </summary>
    /// <param name="duration">The time to move.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the time was reached and everything it set going has settled.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> for a negative duration, a <c>TimeoutError</c> when the test would exceed its virtual time budget.</exception>
    ValueTask Advance(TimeSpan duration, CancellationToken cancellation = default);

    /// <summary>
    /// Waits until the condition returns true. Virtual time passes while waiting, as much as real time does, so timers and sleeps the condition depends on fire.
    /// </summary>
    /// <param name="condition">The function to call, which returns a Condition.</param>
    /// <param name="timeout">How much virtual time may pass.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing when the condition is true.</returns>
    /// <exception cref="ScriptException">A <c>TimeoutError</c> when the condition is still false at the deadline.</exception>
    ValueTask WaitUntil(IScriptCallable condition, TimeSpan timeout, CancellationToken cancellation = default);

    /// <summary>
    /// Waits until the scheduler and the windows have nothing left to do.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing when everything is quiet.</returns>
    ValueTask Settle(CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="clock">The virtual clock of the test.</param>
/// <param name="scheduler">Gets the scheduler of the current run.</param>
/// <param name="runtime">Gets the UI runtime of the current run, or <see langword="null" />.</param>
/// <param name="budget">The most virtual time the test may move.</param>
/// <param name="poll">The real time between two checks of a waited condition.</param>
internal sealed class TimeAutomation(IVirtualClock clock, Func<IInstanceScheduler> scheduler, Func<IUiRuntime?> runtime, TimeSpan budget, TimeSpan poll) : ITimeAutomation
{
    private readonly TimeSpan origin = clock.Monotonic;

    /// <inheritdoc />
    public async ValueTask Advance(TimeSpan duration, CancellationToken cancellation = default)
    {
        if (duration < TimeSpan.Zero)
        {
            throw ScriptException.ValueError("A duration to advance by cannot be negative");
        }

        if (clock.Monotonic - origin + duration > budget)
        {
            throw ScriptException.TimeoutError($"The test would move the virtual clock beyond its budget of {budget}");
        }

        await Settle(cancellation);
        await clock.Advance(duration, cancellation);
        if (runtime() is { } ui)
        {
            await ui.Host.Advance(duration, cancellation);
        }

        await Settle(cancellation);
    }

    /// <inheritdoc />
    public async ValueTask WaitUntil(IScriptCallable condition, TimeSpan timeout, CancellationToken cancellation = default)
    {
        TimeSpan deadline = clock.Monotonic + timeout;
        Stopwatch watch = Stopwatch.StartNew();
        TimeSpan counted = TimeSpan.Zero;
        while (true)
        {
            await Settle(cancellation);
            ScriptValue answer = await condition.Invoke(CallArguments.Empty, cancellation);
            if (answer is not ConditionValue flag)
            {
                throw ScriptException.TypeError($"The condition of Automation.WaitUntil must return a Condition but returned {answer.TypeName}");
            }

            if (flag.Value)
            {
                return;
            }

            TimeSpan remaining = deadline - clock.Monotonic;
            if (remaining <= TimeSpan.Zero)
            {
                throw ScriptException.TimeoutError($"The condition was still false after {timeout}");
            }

            await Task.Delay(poll, cancellation);
            TimeSpan elapsed = watch.Elapsed - counted;
            counted += elapsed;
            TimeSpan step = elapsed < poll ? poll : elapsed;
            await Advance(step < remaining ? step : remaining, cancellation);
        }
    }

    /// <inheritdoc />
    public async ValueTask Settle(CancellationToken cancellation = default)
    {
        if (runtime() is { } ui)
        {
            await ui.Host.Settle(scheduler(), cancellation);
            return;
        }

        await scheduler().Settle(cancellation);
    }
}
