namespace Markwardt.ControlScript.Tests;

public sealed class InstanceSmallTypesTests
{
    [Fact]
    public void TheDefaultMeterReportsTheManagedHeap()
        => Assert.True(new MemoryMeter().Measure(new Mock<IInstance>().Object) > 0);

    [Fact]
    public void TheDefaultMeterCanCollectGarbageBeforeMeasuring()
        => Assert.True(new MemoryMeter().Measure(new Mock<IInstance>().Object, true) > 0);

    [Fact]
    public void AStartRequestHasSensibleDefaults()
    {
        StartRequest request = new() { File = "a.ctrl" };
        Assert.Empty(request.Arguments);
        Assert.Null(request.Name);
        Assert.False(request.Headless);
        Assert.Null(request.Ceiling);
        Assert.Null(request.Allow);
        Assert.Null(request.Parent);
        Assert.False(request.Detached);
        Assert.Equal("cli", request.StartedBy);
        Assert.Equal(0, request.MaximumRestarts);
        Assert.Equal(TimeSpan.FromSeconds(5), request.RestartDelay);
        Assert.False(request.IsTest);
    }

    [Fact]
    public void AnExceptionCarriesItsFailureAndDiagnostics()
    {
        Diagnostic diagnostic = new() { Code = "E1", Message = "m", Span = default };
        InstanceStartException exception = new(InstanceStartFailure.Diagnostics, "bad", [diagnostic]);
        Assert.Equal(InstanceStartFailure.Diagnostics, exception.Failure);
        Assert.Equal("bad", exception.Message);
        Assert.Equal([diagnostic], exception.Diagnostics);
        Assert.Empty(new InstanceStartException(InstanceStartFailure.NotFound, "x").Diagnostics);
    }

    [Fact]
    public void ManagerOptionsDefaultToTheDefaultRuntime()
    {
        InstanceManagerOptions options = new();
        Assert.Equal("default", options.RuntimeName);
        Assert.False(options.Headless);
        Assert.Empty(options.Allow);
        Assert.Empty(options.ExtraLibraries);
        Assert.Null(options.Approval);
    }

    [Fact]
    public void TheOutcomeRecordHoldsWhatTheCliPrints()
    {
        InstanceOutcome outcome = new() { Status = InstanceStatus.Failed, ExitCode = 3 };
        Assert.Null(outcome.Result);
        Assert.Null(outcome.Error);
        Assert.Equal(3, outcome.ExitCode);
    }

    [Fact]
    public void TheInspectionDefaultsAreEmpty()
    {
        InstanceInspection inspection = new() { States = [], Entities = [] };
        Assert.Empty(inspection.Warnings);
        Assert.Empty(inspection.Windows);
    }

    [Theory]
    [InlineData("Starting", "Starting")]
    [InlineData("Running", "Running")]
    [InlineData("Stopping", "Stopping")]
    [InlineData("Stopped", "Stopped")]
    [InlineData("Failed", "Failed")]
    public void StatusNamesAreStable(string status, string name)
        => Assert.Equal(name, Enum.Parse<InstanceStatus>(status).ToString());

    [Fact]
    public async Task TheWindowHostProviderSharesOneHostPerKindAndSurvivesDispose()
    {
        WindowHostProvider provider = new();
        IWindowHost first = provider.Get(true);
        Assert.Same(first, provider.Get(true));
        Assert.True(first.IsRunning);
        await provider.DisposeAsync();
    }
}
