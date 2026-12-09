namespace Markwardt.ControlScript.Tests;

public sealed class ReloadReportTests
{
    [Fact]
    public void AnAppliedReportHasNoReasonAndEmptyLists()
    {
        ReloadReport report = new() { Applied = true };
        Assert.Null(report.RejectedReason);
        Assert.False(report.WaitingForApproval);
        Assert.Empty(report.Diagnostics);
        Assert.Empty(report.EntitiesAdded);
        Assert.Empty(report.EntitiesRemoved);
        Assert.Empty(report.StatesKept);
        Assert.Empty(report.StatesNew);
        Assert.Empty(report.StatesDropped);
        Assert.Empty(report.StatesReset);
        Assert.Empty(report.FunctionsChanged);
        Assert.Empty(report.WindowsRebuilt);
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void RecordsCompareByValue()
        => Assert.Equal(new ReloadReset { Name = "a", Reason = "r" }, new ReloadReset { Name = "a", Reason = "r" });

    [Fact]
    public void ARejectedReportCarriesItsReason()
    {
        ReloadReport report = new() { Applied = false, RejectedReason = "bad", WaitingForApproval = true };
        Assert.False(report.Applied);
        Assert.Equal("bad", report.RejectedReason);
        Assert.True(report.WaitingForApproval);
    }

    [Fact]
    public void EntityChangesStartEmpty()
    {
        EntityChanges changes = new();
        Assert.Empty(changes.Added);
        Assert.Empty(changes.Removed);
    }
}
