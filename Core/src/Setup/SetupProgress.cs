namespace Markwardt.AutoSystem;

/// <summary>A progress report of the setup.</summary>
/// <param name="Index">The one-based number of the step.</param>
/// <param name="Total">The number of steps.</param>
/// <param name="StepId">The step identifier.</param>
/// <param name="Title">The step title.</param>
/// <param name="Phase">What happened.</param>
/// <param name="Summary">The agent's summary, once there is one.</param>
/// <param name="Activity">What the step is doing right now, when it said.</param>
/// <param name="Output">A line a script step wrote.</param>
public sealed record SetupProgress(int Index, int Total, string StepId, string Title, SetupPhase Phase, string? Summary, string? Activity = null, string? Output = null);
