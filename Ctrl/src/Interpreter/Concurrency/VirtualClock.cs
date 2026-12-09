namespace Markwardt.ControlScript;

/// <summary>
/// A clock for tests that moves only when told to. Advancing it hands out time in order: waiters are resumed one at a time at their due instants and, when a
/// <see cref="Settlement"/> is attached, each one runs to its next suspension before the next is resumed, so timers that re-arm themselves fire the right number of times.
/// </summary>
internal interface IVirtualClock : IClock
{
    /// <summary>
    /// Gets or sets what <see cref="Advance(TimeSpan, CancellationToken)"/> waits on between waiters, normally the instance scheduler.
    /// </summary>
    ISettlement? Settlement { get; set; }

    /// <summary>
    /// Gets how many <see cref="IClock.Sleep(TimeSpan, CancellationToken)"/> calls are waiting.
    /// </summary>
    int WaiterCount { get; }

    /// <summary>
    /// Waits until the instance is quiet so work that was just started has registered its sleeps, then moves time forward, resuming every sleeper that falls due in the order of its due time, then arrival.
    /// </summary>
    /// <param name="duration">The time to move.</param>
    /// <param name="cancellation">Stops advancing.</param>
    /// <returns>A task completing when the time has been reached and the resumed work has settled.</returns>
    ValueTask Advance(TimeSpan duration, CancellationToken cancellation = default);
}

/// <summary>
/// The default virtual clock. It starts at the real time (or a given instant) and keeps a monotonic reading that starts at zero.
/// </summary>
internal sealed class VirtualClock : IVirtualClock
{
    /// <summary>
    /// A sleeper waiting for its due time.
    /// </summary>
    /// <param name="due">The monotonic time at which it resumes.</param>
    /// <param name="sequence">The arrival order, which breaks ties between equal due times.</param>
    /// <param name="completion">What resumes the sleeper.</param>
    private sealed class Waiter(TimeSpan due, long sequence, ContextCompletion<bool> completion)
    {
        /// <summary>
        /// Gets the monotonic time at which the sleeper resumes.
        /// </summary>
        public TimeSpan Due { get; } = due;

        /// <summary>
        /// Gets the arrival order.
        /// </summary>
        public long Sequence { get; } = sequence;

        /// <summary>
        /// Gets what resumes the sleeper.
        /// </summary>
        public ContextCompletion<bool> Completion { get; } = completion;
    }

    /// <summary>
    /// Creates a clock.
    /// </summary>
    /// <param name="start">The instant it starts at, or <see langword="null" /> for the real current time.</param>
    /// <param name="timeZone">The time zone of local times, or <see langword="null" /> for the machine's.</param>
    public VirtualClock(DateTimeOffset? start = null, TimeZoneInfo? timeZone = null)
    {
        this.start = start ?? DateTimeOffset.UtcNow;
        TimeZone = timeZone ?? TimeZoneInfo.Local;
    }

    private readonly object gate = new();
    private readonly List<Waiter> waiters = [];
    private readonly DateTimeOffset start;
    private TimeSpan elapsed;
    private long sequence;

    /// <inheritdoc />
    public ISettlement? Settlement { get; set; }

    /// <inheritdoc />
    public DateTimeOffset Now => TimeZoneInfo.ConvertTime(start + Monotonic, TimeZone);

    /// <inheritdoc />
    public TimeSpan Monotonic
    {
        get
        {
            lock (gate)
            {
                return elapsed;
            }
        }
    }

    /// <inheritdoc />
    public TimeZoneInfo TimeZone { get; }

    /// <inheritdoc />
    public int WaiterCount
    {
        get
        {
            lock (gate)
            {
                return waiters.Count;
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask Sleep(TimeSpan duration, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        if (duration <= TimeSpan.Zero)
        {
            await Task.Yield();
            return;
        }

        ContextCompletion<bool> completion = new();
        Waiter waiter;
        lock (gate)
        {
            waiter = new Waiter(elapsed + duration, sequence++, completion);
            waiters.Add(waiter);
        }

        using CancellationTokenRegistration registration = cancellation.Register(() =>
        {
            lock (gate)
            {
                if (!waiters.Remove(waiter))
                {
                    return;
                }
            }

            completion.SetCanceled(cancellation);
        });
        await completion.Completion;
    }

    /// <inheritdoc />
    public async ValueTask Advance(TimeSpan duration, CancellationToken cancellation = default)
    {
        await Settle(cancellation);
        TimeSpan target;
        lock (gate)
        {
            target = elapsed + duration;
        }

        while (true)
        {
            cancellation.ThrowIfCancellationRequested();
            Waiter? next;
            lock (gate)
            {
                next = waiters.Where(waiter => waiter.Due <= target).OrderBy(waiter => waiter.Due).ThenBy(waiter => waiter.Sequence).FirstOrDefault();
                if (next is null)
                {
                    elapsed = target > elapsed ? target : elapsed;
                    break;
                }

                waiters.Remove(next);
                elapsed = next.Due > elapsed ? next.Due : elapsed;
            }

            next.Completion.SetResult(true);
            await Settle(cancellation);
        }

        await Settle(cancellation);
    }

    private async ValueTask Settle(CancellationToken cancellation = default)
    {
        if (Settlement is null)
        {
            await Task.Yield();
            return;
        }

        await Settlement.Settle(cancellation);
    }
}
