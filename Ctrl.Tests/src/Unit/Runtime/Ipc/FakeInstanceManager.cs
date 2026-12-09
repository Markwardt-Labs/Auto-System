namespace Markwardt.ControlScript.Tests;

internal sealed class FakeInstanceManager(InstanceManagerOptions options) : IInstanceManager
{
    public event Action<IInstance>? Started
    {
        add { }
        remove { }
    }

    public event Action<IInstance>? Stopped
    {
        add { }
        remove { }
    }

    public InstanceManagerOptions Options { get; } = options;

    public string RuntimeName => Options.RuntimeName;

    public bool IsHeadless => Options.Headless;

    public IReadOnlyList<IInstance> Instances => [];

    public ITrustService Trust => throw new NotSupportedException();

    public ValueTask<IInstance> Start(StartRequest request, CancellationToken cancellation = default)
        => throw new NotSupportedException();

    public IInstance? Find(string idOrName)
        => null;

    public IReadOnlyList<IInstance> FindAll(string target)
        => [];

    public void Forget(IInstance instance)
    {
    }

    public ValueTask StopAll(CancellationToken cancellation = default)
        => ValueTask.CompletedTask;

    public ValueTask DisposeAsync()
        => ValueTask.CompletedTask;
}
