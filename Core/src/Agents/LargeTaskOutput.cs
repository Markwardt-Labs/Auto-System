namespace Markwardt.AutoSystem;

/// <summary>The answer of the tool that moves a request to high effort.</summary>
/// <param name="Next">What the agent does next.</param>
public sealed record LargeTaskOutput(string Next);
