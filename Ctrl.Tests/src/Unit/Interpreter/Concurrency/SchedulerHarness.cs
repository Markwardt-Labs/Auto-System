namespace Markwardt.ControlScript.Tests;

internal sealed class SchedulerHarness : IAsyncDisposable
{
    public SchedulerHarness()
    {
        Scheduler = new InstanceScheduler();
        Clock = new VirtualClock(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), TimeZoneInfo.Utc) { Settlement = Scheduler };
        Graph = new ReactiveGraph(Scheduler);
        Scheduler.Failed += failure =>
        {
            lock (Failures)
            {
                Failures.Add(failure);
            }
        };
    }

    public InstanceScheduler Scheduler { get; }

    public VirtualClock Clock { get; }

    public ReactiveGraph Graph { get; }

    public List<TaskFailure> Failures { get; } = [];

    public List<string> Log { get; } = [];

    public ValueTask Run(Action action)
        => Scheduler.Run(action);

    public ValueTask<TResult> Run<TResult>(Func<TResult> action)
        => Scheduler.Run(action);

    public async ValueTask Settle()
        => await Scheduler.Settle().AsTask().WaitAsync(TimeSpan.FromSeconds(10));

    public async ValueTask Advance(TimeSpan duration)
        => await Clock.Advance(duration).AsTask().WaitAsync(TimeSpan.FromSeconds(10));

    public TaskHandle Start(Func<CancellationToken, ValueTask<ScriptValue>> body, string? name = null)
        => Scheduler.Start(body, name);

    public TaskHandle Spawn(Func<CancellationToken, ValueTask> body, string? name = null)
        => Scheduler.Start(
            async token =>
            {
                await body(token);
                return NullValue.Instance;
            },
            name);

    public TaskHandle Child(Func<CancellationToken, ValueTask> body, string? name = null, bool detached = false)
        => Scheduler.Start(
            async token =>
            {
                await body(token);
                return NullValue.Instance;
            },
            name,
            detached);

    public async ValueTask<ScriptValue> Await(TaskHandle task)
        => await task.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(10));

    public ValueTask Sleep(int milliseconds, CancellationToken cancellation = default)
        => Clock.Sleep(TimeSpan.FromMilliseconds(milliseconds), cancellation);

    public void Note(string text)
    {
        lock (Log)
        {
            Log.Add(text);
        }
    }

    public async ValueTask DisposeAsync()
    {
        Graph.Dispose();
        await Scheduler.Shutdown(TimeSpan.FromSeconds(2));
    }
}
