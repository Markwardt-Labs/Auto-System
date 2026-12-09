namespace Markwardt.AutoSystem;

/// <summary>How a run of the setup ended.</summary>
public enum SetupOutcome
{
    /// <summary>Every step finished.</summary>
    Completed,

    /// <summary>A step finished and asked for a restart; run again afterwards to continue.</summary>
    RebootRequired,

    /// <summary>A step failed.</summary>
    Failed,
}
