namespace Markwardt.ControlScript;

/// <summary>
/// Something that can wait until all queued work has run, which lets a virtual clock hand out time deterministically.
/// </summary>
internal interface ISettlement
{
    /// <summary>
    /// Waits until the work queue is empty and no slice is running. Work that is waiting for a clock, another task or an external event does not count.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing when the scheduler is quiet.</returns>
    ValueTask Settle(CancellationToken cancellation = default);
}
