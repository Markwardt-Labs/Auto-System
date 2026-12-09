namespace Markwardt.AutoSystem.Tests;

public sealed class ProgressEstimatorTests
{
    private readonly ManualTime time = new();

    [Fact]
    public void ProgressMovesWithTimeWithinAStageAndNeverReachesTheStageEnd()
    {
        ProgressEstimator estimator = new(time);
        estimator.Reset([100, 100]);
        estimator.Begin(0);
        Assert.Equal(0, estimator.Percent);
        time.Advance(TimeSpan.FromSeconds(50));
        int half = estimator.Percent;
        Assert.InRange(half, 10, 25);
        time.Advance(TimeSpan.FromHours(1));
        Assert.InRange(estimator.Percent, half, 48);
    }

    [Fact]
    public void FinishedStagesCountByTheirEstimatedDuration()
    {
        ProgressEstimator estimator = new(time);
        estimator.Reset([10, 90]);
        estimator.Begin(1);
        Assert.Equal(10, estimator.Percent);
        estimator.Begin(1);
        estimator.Report(0.5);
        Assert.Equal(55, estimator.Percent);
    }

    [Fact]
    public void ThePercentNeverGoesBackwards()
    {
        ProgressEstimator estimator = new(time);
        estimator.Reset([100]);
        estimator.Begin(0);
        estimator.Report(0.8);
        Assert.Equal(80, estimator.Percent);
        estimator.Report(0.2);
        Assert.Equal(80, estimator.Percent);
    }

    [Fact]
    public void FinishGivesOneHundred()
    {
        ProgressEstimator estimator = new(time);
        estimator.Reset([5]);
        estimator.Begin(0);
        estimator.Finish();
        Assert.Equal(100, estimator.Percent);
    }

    private sealed class ManualTime : TimeProvider
    {
        private long ticks;

        public override long TimestampFrequency => 1000;

        public void Advance(TimeSpan span)
            => ticks += (long)span.TotalMilliseconds;

        public override long GetTimestamp()
            => ticks;
    }
}
