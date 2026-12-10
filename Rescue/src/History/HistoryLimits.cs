namespace Markwardt.AutoSystem.Rescue;

/// <summary>How much history is kept.</summary>
internal sealed record HistoryLimits
{
    /// <summary>Gets how many of the newest versions of each script are kept.</summary>
    public int Newest { get; init; } = 20;

    /// <summary>Gets how long the last version of each day is kept as well, so that a script that is rewritten again and again does not push out all of its past.</summary>
    public TimeSpan Daily { get; init; } = TimeSpan.FromDays(30);

    /// <summary>Gets how long the history of a deleted script is kept.</summary>
    public TimeSpan Deleted { get; init; } = TimeSpan.FromDays(90);

    /// <summary>Gets the most bytes the whole history takes.</summary>
    public long Bytes { get; init; } = 500L * 1024 * 1024;

    /// <summary>Gets the largest file that is saved; scripts are far smaller, so a larger one is data.</summary>
    public long FileBytes { get; init; } = 1024 * 1024;
}
