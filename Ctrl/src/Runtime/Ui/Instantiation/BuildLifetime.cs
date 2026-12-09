namespace Markwardt.ControlScript;

/// <summary>
/// The things one piece of built UI owns, which die with it: bindings, effects and the scene nodes it created. A branch of an <c>if</c> or an item of a <c>for</c> has its own lifetime that ends when it is replaced.
/// </summary>
/// <param name="window">The window the nodes belong to.</param>
internal sealed class BuildLifetime(IWindowInstance window) : IDisposable
{
    private readonly List<IDisposable> resources = [];
    private readonly List<SceneNode> nodes = [];
    private readonly object gate = new();
    private int elements;
    private bool disposed;

    /// <summary>
    /// Adds a resource to dispose with the lifetime.
    /// </summary>
    /// <param name="resource">The resource.</param>
    public void Add(IDisposable resource)
    {
        lock (gate)
        {
            if (!disposed)
            {
                resources.Add(resource);
                return;
            }
        }

        resource.Dispose();
    }

    /// <summary>
    /// Stops owning a resource without disposing it.
    /// </summary>
    /// <param name="resource">The resource.</param>
    public void Remove(IDisposable resource)
    {
        lock (gate)
        {
            resources.Remove(resource);
        }
    }

    /// <summary>
    /// Takes one element of the window's budget for as long as the lifetime lasts.
    /// </summary>
    /// <exception cref="ScriptException">The window already holds as many elements as it may.</exception>
    public void Reserve()
    {
        lock (gate)
        {
            if (!disposed)
            {
                window.ReserveElement();
                elements++;
            }
        }
    }

    /// <summary>
    /// Records a node created for the lifetime.
    /// </summary>
    /// <param name="node">The node.</param>
    public void Track(SceneNode node)
    {
        lock (gate)
        {
            nodes.Add(node);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        IDisposable[] toDispose;
        SceneNode[] toForget;
        int released;
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            toDispose = [.. resources];
            toForget = [.. nodes];
            released = elements;
            elements = 0;
            resources.Clear();
            nodes.Clear();
        }

        foreach (IDisposable resource in toDispose)
        {
            resource.Dispose();
        }

        window.Unregister(toForget);
        window.ReleaseElements(released);
    }
}
