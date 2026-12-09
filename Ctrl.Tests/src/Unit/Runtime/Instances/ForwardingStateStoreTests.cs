namespace Markwardt.ControlScript.Tests;

public sealed class ForwardingStateStoreTests
{
    private readonly Mock<IStateStore> target = new();
    private readonly StateKey key = new() { Kind = StateStorageKind.Persisted, Key = "count" };

    [Fact]
    public async Task CallsBeforeATargetIsSetAreUnsupported()
    {
        ForwardingStateStore store = new();
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await store.Load(key));
        Assert.Equal("UnsupportedError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task CallsAreForwardedToTheTarget()
    {
        target.Setup(candidate => candidate.Load(key, It.IsAny<CancellationToken>())).ReturnsAsync(new IntegerValue(4));
        ForwardingStateStore store = new() { Target = target.Object };
        Assert.Equal("4", (await store.Load(key))!.Describe());
        await store.Save(key, new IntegerValue(5));
        target.Verify(candidate => candidate.Save(key, It.Is<ScriptValue>(value => value.Describe() == "5"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void WatchIsForwarded()
    {
        Mock<IDisposable> subscription = new();
        Action<ScriptValue> handler = _ => { };
        target.Setup(candidate => candidate.Watch(key, handler)).Returns(subscription.Object);
        ForwardingStateStore store = new() { Target = target.Object };
        Assert.Same(subscription.Object, store.Watch(key, handler));
    }

    [Fact]
    public async Task RejectionsAreForwardedAndAnnounced()
    {
        ForwardingStateStore store = new() { Target = target.Object };
        List<(StateKey Key, string Reason)> announced = [];
        store.Rejected += (rejected, reason) => announced.Add((rejected, reason));
        await store.Reject(key, new StringValue("old"), "too old");
        target.Verify(candidate => candidate.Reject(key, It.IsAny<ScriptValue>(), "too old", It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal([(key, "too old")], announced);
    }

    [Fact]
    public async Task ChangingTheTargetRedirectsCalls()
    {
        Mock<IStateStore> other = new();
        ForwardingStateStore store = new() { Target = target.Object };
        store.Target = other.Object;
        await store.Save(key, NullValue.Instance);
        other.Verify(candidate => candidate.Save(key, It.IsAny<ScriptValue>(), It.IsAny<CancellationToken>()), Times.Once);
        target.Verify(candidate => candidate.Save(key, It.IsAny<ScriptValue>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
