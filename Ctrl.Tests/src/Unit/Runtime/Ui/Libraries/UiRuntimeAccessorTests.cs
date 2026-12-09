namespace Markwardt.ControlScript.Tests;

public sealed class UiRuntimeAccessorTests
{
    private readonly Mock<IUiRuntime> first = new();
    private readonly Mock<IUiRuntime> second = new();

    [Fact]
    public void CurrentThrowsWhenNoInstanceIsRunning()
        => Assert.Throws<InvalidOperationException>(() => new UiRuntimeAccessor().Current);

    [Fact]
    public void EnteringMakesARuntimeCurrentUntilTheScopeIsDisposed()
    {
        UiRuntimeAccessor accessor = new();

        using (accessor.Enter(first.Object))
        {
            Assert.Same(first.Object, accessor.Current);
        }

        Assert.Throws<InvalidOperationException>(() => accessor.Current);
    }

    [Fact]
    public void ScopesNestAndRestoreThePreviousRuntime()
    {
        UiRuntimeAccessor accessor = new();

        using (accessor.Enter(first.Object))
        {
            using (accessor.Enter(second.Object))
            {
                Assert.Same(second.Object, accessor.Current);
            }

            Assert.Same(first.Object, accessor.Current);
        }
    }

    [Fact]
    public void TheFallbackIsUsedWhenNothingWasEntered()
    {
        UiRuntimeAccessor accessor = new() { Fallback = first.Object };

        Assert.Same(first.Object, accessor.Current);
    }

    [Fact]
    public void AnEnteredRuntimeBeatsTheFallback()
    {
        UiRuntimeAccessor accessor = new() { Fallback = first.Object };

        using (accessor.Enter(second.Object))
        {
            Assert.Same(second.Object, accessor.Current);
        }

        Assert.Same(first.Object, accessor.Current);
    }

    [Fact]
    public async Task TheEnteredRuntimeFlowsAcrossAwaits()
    {
        UiRuntimeAccessor accessor = new();

        using (accessor.Enter(first.Object))
        {
            await Task.Yield();
            await Task.Delay(1);
            Assert.Same(first.Object, accessor.Current);
        }
    }
}
