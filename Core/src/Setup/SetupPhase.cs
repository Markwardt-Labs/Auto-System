namespace Markwardt.AutoSystem;

/// <summary>What happened to a step.</summary>
public enum SetupPhase
{
    /// <summary>The agent was given the step.</summary>
    Started,

    /// <summary>The step finished.</summary>
    Succeeded,

    /// <summary>The step failed.</summary>
    Failed,

    /// <summary>The step is under way and reported what it is doing.</summary>
    Working,
}
