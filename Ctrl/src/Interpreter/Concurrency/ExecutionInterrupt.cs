namespace Markwardt.ControlScript;

/// <summary>
/// Tells running script code that it has to end now although its task's token may not be able to reach it: a loop that never suspends blocks the scheduler that would have to deliver the cancellation.
/// </summary>
internal interface IExecutionInterrupt
{
    /// <summary>
    /// Gets the flag that is raised while the running script code has to end. The evaluator keeps it and reads it at loop iterations and calls, where a call through this interface would be measurable.
    /// </summary>
    InterruptFlag Flag { get; }
}

/// <summary>
/// A flag raised from any thread and read by the thread that runs script code.
/// </summary>
internal sealed class InterruptFlag
{
    private volatile bool isRaised;

    /// <summary>
    /// Gets or sets whether the flag is raised.
    /// </summary>
    public bool IsRaised
    {
        get => isRaised;
        set => isRaised = value;
    }
}
