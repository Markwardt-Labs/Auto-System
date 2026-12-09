namespace Markwardt.ControlScript.Tests;

public sealed class InstanceHandleTests : IAsyncLifetime
{
    public InstanceHandleTests()
    {
        instance.SetupGet(candidate => candidate.Id).Returns("i1");
        instance.SetupGet(candidate => candidate.Status).Returns(InstanceStatus.Starting);
    }

    private readonly InstanceScheduler scheduler = new();
    private readonly Mock<IInstance> instance = new();

    public Task InitializeAsync()
        => Task.CompletedTask;

    public async Task DisposeAsync()
        => await scheduler.DisposeAsync();

    private async Task<InstanceHandle> Create()
        => await scheduler.Run(() => new InstanceHandle(instance.Object, new ReactiveGraph(scheduler), scheduler));

    [Fact]
    public async Task TheHandleIsAnInstanceHandleCompareddByIdentity()
    {
        InstanceHandle handle = await Create();
        InstanceHandle other = await Create();
        Assert.Equal("Instance", handle.TypeName);
        Assert.False(handle.Equals(other));
        Assert.True(handle.Equals(handle));
        Assert.Same(instance.Object, handle.Instance);
    }

    [Theory]
    [InlineData("Starting", "Starting")]
    [InlineData("Running", "Running")]
    [InlineData("Stopping", "Running")]
    [InlineData("Stopped", "Stopped")]
    [InlineData("Failed", "Failed")]
    public async Task StatusMapsToTheScriptEnumeration(string status, string expected)
    {
        instance.SetupGet(candidate => candidate.Status).Returns(Enum.Parse<InstanceStatus>(status));
        InstanceHandle handle = await Create();
        Assert.Equal(expected, ((EnumerationMember)await scheduler.Run(() => handle.Status)).Name);
    }

    [Fact]
    public async Task StatusFollowsTheInstance()
    {
        InstanceHandle handle = await Create();
        instance.SetupGet(candidate => candidate.Status).Returns(InstanceStatus.Running);
        instance.Raise(candidate => candidate.Changed += null, instance.Object);
        await scheduler.Settle();
        Assert.Equal("Running", ((EnumerationMember)await scheduler.Run(() => handle.Status)).Name);
    }

    [Fact]
    public async Task ADisposedHandleStopsListening()
    {
        InstanceHandle handle = await Create();
        handle.Dispose();
        instance.SetupGet(candidate => candidate.Status).Returns(InstanceStatus.Failed);
        instance.Raise(candidate => candidate.Changed += null, instance.Object);
        await scheduler.Settle();
        Assert.Equal("Starting", ((EnumerationMember)await scheduler.Run(() => handle.Status)).Name);
    }

    [Fact]
    public async Task ADependentBindingIsNotifiedOfStatusChanges()
    {
        ReactiveGraph graph = new(scheduler);
        List<string> seen = [];
        InstanceHandle? handle = null;
        IBinding? binding = null;
        await scheduler.Run(() =>
        {
            handle = new InstanceHandle(instance.Object, graph, scheduler);
            binding = graph.CreateBinding("status", () => handle.Status, value => seen.Add(((EnumerationMember)value).Name));
        });
        instance.SetupGet(candidate => candidate.Status).Returns(InstanceStatus.Stopped);
        instance.Raise(candidate => candidate.Changed += null, instance.Object);
        await scheduler.Settle();
        Assert.Equal(["Stopped"], seen);
        binding!.Dispose();
    }
}
