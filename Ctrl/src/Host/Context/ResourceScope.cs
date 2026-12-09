namespace Markwardt.ControlScript;

/// <summary>
/// Collects the resources an instance opens (databases, watchers, temporary folders) and releases them when it stops.
/// </summary>
internal interface IResourceScope
{
    /// <summary>
    /// Tracks a resource to release when the instance stops.
    /// </summary>
    /// <param name="resource">The resource.</param>
    void Track(IAsyncDisposable resource);

    /// <summary>
    /// Stops tracking a resource that was released early.
    /// </summary>
    /// <param name="resource">The resource.</param>
    void Release(IAsyncDisposable resource);

    /// <summary>
    /// Releases every tracked resource.
    /// </summary>
    /// <returns>A task completing when all are released.</returns>
    ValueTask DisposeAll();
}

/// <summary>
/// The default resource scope.
/// </summary>
internal sealed class ResourceScope : IResourceScope
{
    private readonly List<IAsyncDisposable> resources = [];
    private readonly Lock gate = new();

    /// <inheritdoc />
    public void Track(IAsyncDisposable resource)
    {
        lock (gate)
        {
            resources.Add(resource);
        }
    }

    /// <inheritdoc />
    public void Release(IAsyncDisposable resource)
    {
        lock (gate)
        {
            resources.Remove(resource);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAll()
    {
        List<IAsyncDisposable> snapshot;
        lock (gate)
        {
            snapshot = [.. resources];
            resources.Clear();
        }

        foreach (IAsyncDisposable resource in snapshot)
        {
            try
            {
                await resource.DisposeAsync();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ObjectDisposedException or InvalidOperationException)
            {
            }
        }
    }
}
