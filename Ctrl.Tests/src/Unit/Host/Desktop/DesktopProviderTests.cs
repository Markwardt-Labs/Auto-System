namespace Markwardt.ControlScript.Tests;

public sealed class DesktopProviderTests
{
    private readonly Mock<IDesktopProber> prober = new();

    private DesktopProfile Profile()
        => new() { Session = new DesktopSession { Kind = "Headless" }, Backend = new FakeDesktopBackend(), Capabilities = new HashSet<string>() };

    [Fact]
    public void NothingIsProbedUntilTheProfileIsRead()
    {
        _ = new DesktopProvider(prober.Object);
        prober.Verify(item => item.Probe(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void TheProfileIsProbedOnceAndShared()
    {
        DesktopProfile profile = Profile();
        prober.Setup(item => item.Probe(It.IsAny<CancellationToken>())).ReturnsAsync(profile);
        DesktopProvider provider = new(prober.Object);
        Assert.Same(profile, provider.Profile);
        Assert.Same(profile, provider.Profile);
        prober.Verify(item => item.Probe(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void ConcurrentReadersProbeOnce()
    {
        DesktopProfile profile = Profile();
        prober.Setup(item => item.Probe(It.IsAny<CancellationToken>())).Returns(async () =>
        {
            await Task.Delay(50);
            return profile;
        });
        DesktopProvider provider = new(prober.Object);
        Parallel.For(0, 8, _ => Assert.Same(profile, provider.Profile));
        prober.Verify(item => item.Probe(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void ReadingFromAThreadWhoseSynchronizationContextNeverRunsPostedWorkDoesNotDeadlock()
    {
        DesktopProfile profile = Profile();
        prober.Setup(item => item.Probe(It.IsAny<CancellationToken>())).Returns(async () =>
        {
            await Task.Yield();
            return profile;
        });
        DesktopProvider provider = new(prober.Object);
        DesktopProfile? read = null;
        Thread thread = new(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new SingleThreadStallContext());
            read = provider.Profile;
        });
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)));
        Assert.Same(profile, read);
    }

    private sealed class SingleThreadStallContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback callback, object? state)
        {
        }
    }
}
