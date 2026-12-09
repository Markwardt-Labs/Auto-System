namespace Markwardt.AutoSystem;

/// <summary>Turns stages with estimated durations into one steadily moving percentage that never goes backwards.</summary>
public interface IProgressEstimator
{
    /// <summary>Gets the overall progress from 0 to 100.</summary>
    int Percent { get; }

    /// <summary>Forgets everything and takes the estimated durations, in seconds, of the stages.</summary>
    /// <param name="weights">The estimated duration of each stage.</param>
    void Reset(IReadOnlyList<double> weights);

    /// <summary>Marks a stage as the one running; every stage before it counts as finished.</summary>
    /// <param name="index">The stage's zero-based position.</param>
    void Begin(int index);

    /// <summary>Gives how far the running stage is, as told by whoever does the work.</summary>
    /// <param name="fraction">A value from 0 to 1.</param>
    void Report(double fraction);

    /// <summary>Marks every stage as finished.</summary>
    void Finish();
}

/// <inheritdoc />
public sealed class ProgressEstimator(TimeProvider clock) : IProgressEstimator
{
    private readonly Lock gate = new();
    private double[] weights = [];
    private int current = -1;
    private long stageStart;
    private double? reported;
    private int shown;
    private bool finished;

    /// <inheritdoc />
    public int Percent
    {
        get
        {
            lock (gate)
            {
                if (finished)
                {
                    return 100;
                }

                double total = weights.Sum();
                if (total <= 0 || current < 0)
                {
                    return shown;
                }

                double done = weights.Take(current).Sum();
                if (current < weights.Length)
                {
                    done += weights[current] * StageFraction();
                }

                shown = Math.Max(shown, (int)Math.Min(99, done * 100 / total));
                return shown;
            }
        }
    }

    /// <inheritdoc />
    public void Reset(IReadOnlyList<double> weights)
    {
        lock (gate)
        {
            this.weights = [.. weights.Select(w => Math.Max(1, w))];
            current = -1;
            reported = null;
            shown = 0;
            finished = false;
        }
    }

    /// <inheritdoc />
    public void Begin(int index)
    {
        lock (gate)
        {
            if (index == current)
            {
                return;
            }

            current = index;
            stageStart = clock.GetTimestamp();
            reported = null;
        }
    }

    /// <inheritdoc />
    public void Report(double fraction)
    {
        lock (gate)
        {
            reported = Math.Clamp(fraction, 0, 0.98);
        }
    }

    /// <inheritdoc />
    public void Finish()
    {
        lock (gate)
        {
            finished = true;
        }
    }

    private double StageFraction()
    {
        if (reported is double value)
        {
            return value;
        }

        double elapsed = clock.GetElapsedTime(stageStart).TotalSeconds;
        return Math.Min(0.95, 1 - Math.Exp(-elapsed / weights[current]));
    }
}
