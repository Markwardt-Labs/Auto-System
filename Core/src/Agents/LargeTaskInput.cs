namespace Markwardt.AutoSystem;

/// <summary>The input of the tool that moves a request to high effort.</summary>
/// <param name="Plan">What the agent is going to do.</param>
public sealed record LargeTaskInput(string? Plan = null);
