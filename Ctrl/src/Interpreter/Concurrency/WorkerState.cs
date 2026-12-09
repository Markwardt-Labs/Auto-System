namespace Markwardt.ControlScript;

/// <summary>
/// The state of the dedicated thread of an <see cref="InstanceScheduler"/>.
/// </summary>
internal enum WorkerState
{
    /// <summary>
    /// There is no thread; the next work starts one.
    /// </summary>
    None,

    /// <summary>
    /// The thread is running work or about to look for more.
    /// </summary>
    Active,

    /// <summary>
    /// The thread waits for work and is woken by a post.
    /// </summary>
    Parked,
}
