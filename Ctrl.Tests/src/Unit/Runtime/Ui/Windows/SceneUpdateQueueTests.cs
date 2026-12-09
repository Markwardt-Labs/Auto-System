namespace Markwardt.ControlScript.Tests;

public sealed class SceneUpdateQueueTests
{
    [Fact]
    public void UpdatesRunAtOnceUntilTheWindowIsAttached()
    {
        SceneUpdateQueue queue = new();
        int ran = 0;

        queue.Post(() => ran++);

        Assert.Equal(1, ran);
        Assert.Equal(0, queue.Pending);
    }

    [Fact]
    public void AttachedQueuesHoldUpdatesUntilDrained()
    {
        SceneUpdateQueue queue = new() { IsAttached = true };
        List<int> order = [];

        queue.Post(() => order.Add(1));
        queue.Post(() => order.Add(2));

        Assert.Empty(order);
        Assert.Equal(2, queue.Pending);
        Assert.Equal(2, queue.Drain());
        Assert.Equal([1, 2], order);
        Assert.Equal(0, queue.Pending);
    }

    [Fact]
    public void QueuedIsRaisedForEveryPostedUpdate()
    {
        SceneUpdateQueue queue = new() { IsAttached = true };
        int raised = 0;
        queue.Queued += () => raised++;

        queue.Post(() => { });
        queue.Post(() => { });

        Assert.Equal(2, raised);
    }

    [Fact]
    public void DrainOfAnEmptyQueueReturnsZero()
        => Assert.Equal(0, new SceneUpdateQueue { IsAttached = true }.Drain());

    [Fact]
    public void UpdatesPostedWhileDrainingAreDrainedToo()
    {
        SceneUpdateQueue queue = new() { IsAttached = true };
        int ran = 0;
        queue.Post(() => queue.Post(() => ran++));

        Assert.Equal(2, queue.Drain());
        Assert.Equal(1, ran);
    }

    [Fact]
    public async Task PostsFromManyThreadsAreAllDrained()
    {
        SceneUpdateQueue queue = new() { IsAttached = true };
        int ran = 0;

        await Task.WhenAll(Enumerable.Range(0, 100).Select(_ => Task.Run(() => queue.Post(() => Interlocked.Increment(ref ran)))));
        queue.Drain();

        Assert.Equal(100, ran);
    }

    [Fact]
    public void QueuedIsNotRaisedForImmediateUpdates()
    {
        SceneUpdateQueue queue = new();
        int raised = 0;
        queue.Queued += () => raised++;

        queue.Post(() => { });

        Assert.Equal(0, raised);
    }
}
