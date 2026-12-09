namespace Markwardt.ControlScript;

/// <summary>
/// The patches from the scheduler to the UI thread for one window. Script code posts plain mutations of the scene tree; the UI thread applies them before it lays out and paints.
/// Until the window is attached to a host the mutations run at once, which is how the initial tree is built.
/// </summary>
internal interface ISceneUpdateQueue
{
    /// <summary>
    /// Occurs after an update was queued, so the host can wake its loop.
    /// </summary>
    event Action? Queued;

    /// <summary>
    /// Gets or sets whether the scene is owned by a UI thread; until then updates apply at once.
    /// </summary>
    bool IsAttached { get; set; }

    /// <summary>
    /// Gets the number of updates waiting.
    /// </summary>
    int Pending { get; }

    /// <summary>
    /// Applies an update now when detached, otherwise queues it for the UI thread.
    /// </summary>
    /// <param name="update">The mutation.</param>
    void Post(Action update);

    /// <summary>
    /// Applies every queued update. Called on the UI thread.
    /// </summary>
    /// <returns>The number of updates applied.</returns>
    int Drain();
}

/// <inheritdoc />
internal sealed class SceneUpdateQueue : ISceneUpdateQueue
{
    private readonly ConcurrentQueue<Action> queue = new();

    /// <inheritdoc />
    public event Action? Queued;

    /// <inheritdoc />
    public bool IsAttached { get; set; }

    /// <inheritdoc />
    public int Pending => queue.Count;

    /// <inheritdoc />
    public void Post(Action update)
    {
        if (!IsAttached)
        {
            update();
            return;
        }

        queue.Enqueue(update);
        Queued?.Invoke();
    }

    /// <inheritdoc />
    public int Drain()
    {
        int count = 0;
        while (queue.TryDequeue(out Action? update))
        {
            update();
            count++;
        }

        return count;
    }
}
