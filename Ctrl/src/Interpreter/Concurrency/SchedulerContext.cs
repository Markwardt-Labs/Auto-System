namespace Markwardt.ControlScript;

/// <summary>
/// The synchronization context of an instance: everything posted to it runs as a slice on the scheduler, one at a time.
/// </summary>
/// <param name="scheduler">The scheduler that runs the work.</param>
internal sealed class SchedulerContext(IInstanceScheduler scheduler) : SynchronizationContext
{
    /// <summary>
    /// Gets the scheduler whose slices run what is posted here.
    /// </summary>
    public IInstanceScheduler Scheduler => scheduler;

    /// <inheritdoc />
    public override void Post(SendOrPostCallback callback, object? state)
        => scheduler.Post(callback, state);

    /// <inheritdoc />
    public override void Send(SendOrPostCallback callback, object? state)
    {
        if (scheduler.IsInSlice)
        {
            callback(state);
            return;
        }

        using ManualResetEventSlim done = new();
        Exception? failure = null;
        scheduler.Post(
            _ =>
            {
                try
                {
                    callback(state);
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                finally
                {
                    done.Set();
                }
            },
            null);
        done.Wait();
        if (failure is not null)
        {
            throw failure;
        }
    }

    /// <inheritdoc />
    public override SynchronizationContext CreateCopy()
        => this;
}
