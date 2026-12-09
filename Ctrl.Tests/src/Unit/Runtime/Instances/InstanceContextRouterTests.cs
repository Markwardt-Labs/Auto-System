namespace Markwardt.ControlScript.Tests;

public sealed class InstanceContextRouterTests
{
    private readonly InstanceContextRouter router = new();

    private IInstanceContext Context(string name)
    {
        Mock<IInstanceContext> context = new();
        context.SetupGet(candidate => candidate.Name).Returns(name);
        return context.Object;
    }

    [Fact]
    public void WithoutAnInstanceAskingThrows()
        => Assert.Throws<InvalidOperationException>(() => router.Current);

    [Fact]
    public void AnEnteredContextIsCurrentUntilTheScopeIsDisposed()
    {
        IInstanceContext context = Context("i1");
        using (router.Enter(context))
        {
            Assert.Same(context, router.Current);
        }

        Assert.Throws<InvalidOperationException>(() => router.Current);
    }

    [Fact]
    public void EnteredContextsNestAndRestore()
    {
        IInstanceContext outer = Context("outer");
        IInstanceContext inner = Context("inner");
        using (router.Enter(outer))
        {
            using (router.Enter(inner))
            {
                Assert.Same(inner, router.Current);
            }

            Assert.Same(outer, router.Current);
        }
    }

    [Fact]
    public async Task ASlicesSchedulerResolvesItsContext()
    {
        InstanceScheduler first = new();
        InstanceScheduler second = new();
        IInstanceContext one = Context("one");
        IInstanceContext two = Context("two");
        using IDisposable registrationOne = router.Register(first, one);
        using IDisposable registrationTwo = router.Register(second, two);
        Assert.Same(one, await first.Run(() => router.Current));
        Assert.Same(two, await second.Run(() => router.Current));
        await first.DisposeAsync();
        await second.DisposeAsync();
    }

    [Fact]
    public async Task AnEnteredContextWinsOverTheScheduler()
    {
        InstanceScheduler scheduler = new();
        IInstanceContext registered = Context("registered");
        IInstanceContext entered = Context("entered");
        using IDisposable registration = router.Register(scheduler, registered);
        IInstanceContext seen = await scheduler.Run(() =>
        {
            using IDisposable scope = router.Enter(entered);
            return router.Current;
        });
        Assert.Same(entered, seen);
        await scheduler.DisposeAsync();
    }

    [Fact]
    public async Task ContinuationsAfterAnAwaitStillResolve()
    {
        InstanceScheduler scheduler = new();
        IInstanceContext context = Context("i1");
        using IDisposable registration = router.Register(scheduler, context);
        TaskHandle task = scheduler.Start(async _ =>
        {
            await Task.Delay(20);
            Assert.Same(context, router.Current);
            return NullValue.Instance;
        });
        await task.Wait();
        await scheduler.DisposeAsync();
    }

    [Fact]
    public async Task DisposingTheRegistrationForgetsTheScheduler()
    {
        InstanceScheduler scheduler = new();
        IDisposable registration = router.Register(scheduler, Context("i1"));
        registration.Dispose();
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await scheduler.Run(() => router.Current));
        await scheduler.DisposeAsync();
    }

    [Fact]
    public void AnUnregisteredThreadWithoutAContextThrows()
        => Assert.Throws<InvalidOperationException>(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new SchedulerContext(new InstanceScheduler()));
            try
            {
                _ = router.Current;
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(null);
            }
        });
}
