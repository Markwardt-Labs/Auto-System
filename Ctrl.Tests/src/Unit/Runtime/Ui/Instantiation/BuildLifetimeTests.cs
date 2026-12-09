namespace Markwardt.ControlScript.Tests;

public sealed class BuildLifetimeTests
{
    private readonly Mock<IWindowInstance> window = new();

    [Fact]
    public void DisposingDisposesEveryResource()
    {
        BuildLifetime lifetime = new(window.Object);
        Mock<IDisposable> first = new();
        Mock<IDisposable> second = new();
        lifetime.Add(first.Object);
        lifetime.Add(second.Object);

        lifetime.Dispose();

        first.Verify(mock => mock.Dispose(), Times.Once);
        second.Verify(mock => mock.Dispose(), Times.Once);
    }

    [Fact]
    public void DisposingTwiceDisposesOnlyOnce()
    {
        BuildLifetime lifetime = new(window.Object);
        Mock<IDisposable> resource = new();
        lifetime.Add(resource.Object);

        lifetime.Dispose();
        lifetime.Dispose();

        resource.Verify(mock => mock.Dispose(), Times.Once);
    }

    [Fact]
    public void ResourcesAddedAfterDisposalAreDisposedAtOnce()
    {
        BuildLifetime lifetime = new(window.Object);
        lifetime.Dispose();
        Mock<IDisposable> late = new();

        lifetime.Add(late.Object);

        late.Verify(mock => mock.Dispose(), Times.Once);
    }

    [Fact]
    public void RemovedResourcesAreNotDisposedWithTheLifetime()
    {
        BuildLifetime lifetime = new(window.Object);
        Mock<IDisposable> resource = new();
        lifetime.Add(resource.Object);
        lifetime.Remove(resource.Object);

        lifetime.Dispose();

        resource.Verify(mock => mock.Dispose(), Times.Never);
    }

    [Fact]
    public void TrackedNodesAreForgottenByTheWindowOnDisposal()
    {
        BuildLifetime lifetime = new(window.Object);
        SceneNode node = new("a", SceneWidgetKind.Text);
        lifetime.Track(node);

        lifetime.Dispose();

        window.Verify(mock => mock.Unregister(It.Is<IEnumerable<SceneNode>>(nodes => nodes.Single() == node)), Times.Once);
    }

    [Fact]
    public void ALifetimeCanOwnAChildLifetime()
    {
        BuildLifetime parent = new(window.Object);
        BuildLifetime child = new(window.Object);
        Mock<IDisposable> resource = new();
        child.Add(resource.Object);
        parent.Add(child);

        parent.Dispose();

        resource.Verify(mock => mock.Dispose(), Times.Once);
    }
}
