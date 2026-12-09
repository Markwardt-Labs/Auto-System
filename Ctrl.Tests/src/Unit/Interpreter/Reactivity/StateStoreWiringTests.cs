namespace Markwardt.ControlScript.Tests;

public sealed class StateStoreWiringTests
{
    private readonly StateKey key = new() { Kind = StateStorageKind.Persisted, Key = "volume" };

    [Fact]
    public async Task HostLayerCanPersistChangesThroughTheChangedEvent()
    {
        await using SchedulerHarness h = new();
        Mock<IStateStore> store = new();
        store.Setup(item => item.Save(key, It.IsAny<ScriptValue>(), It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        IObservableStateCell volume = h.Graph.CreateObservableState("volume", new IntegerValue(50));
        volume.Changed += cell => _ = store.Object.Save(key, cell.Value);

        await h.Run(() => volume.Assign(new IntegerValue(70)));
        await h.Run(() => volume.Assign(new IntegerValue(70)));

        store.Verify(item => item.Save(key, It.Is<ScriptValue>(value => value.ValueEquals(new IntegerValue(70))), It.IsAny<CancellationToken>()), Times.Once);
        store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task StoredValueIsRestoredWithoutBeingWrittenBack()
    {
        await using SchedulerHarness h = new();
        Mock<IStateStore> store = new();
        store.Setup(item => item.Load(key, It.IsAny<CancellationToken>())).Returns(ValueTask.FromResult<ScriptValue?>(new IntegerValue(33)));
        IObservableStateCell volume = h.Graph.CreateObservableState("volume", new IntegerValue(50));
        volume.Changed += cell => _ = store.Object.Save(key, cell.Value);

        ScriptValue? stored = await store.Object.Load(key);
        await h.Run(() => volume.Restore(stored!));

        Assert.Equal(33, ((IntegerValue)volume.Value).Value);
        store.Verify(item => item.Save(It.IsAny<StateKey>(), It.IsAny<ScriptValue>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SharedWriteFromAnotherScriptReachesDependents()
    {
        await using SchedulerHarness h = new();
        Action<ScriptValue>? deliver = null;
        Mock<IStateStore> store = new();
        StateKey shared = new() { Kind = StateStorageKind.Shared, Key = "audio/volume" };
        store.Setup(item => item.Watch(shared, It.IsAny<Action<ScriptValue>>())).Callback<StateKey, Action<ScriptValue>>((_, callback) => deliver = callback).Returns(new ActionDisposable(() => { }));
        IObservableStateCell volume = h.Graph.CreateObservableState("volume", new IntegerValue(50));
        using IDisposable watch = store.Object.Watch(shared, value => _ = h.Run(() => volume.Restore(value)));
        h.Graph.CreateEffect("watch", () =>
        {
            h.Note($"volume={((IntegerValue)volume.Value).Value}");
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        deliver!(new IntegerValue(80));
        await h.Settle();

        Assert.Equal(["volume=50", "volume=80"], h.Log);
    }
}
