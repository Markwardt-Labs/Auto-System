namespace Markwardt.AutoSystem;

/// <summary>The outcome of the check that the agent can work.</summary>
/// <param name="Ready">Whether the agent answered and could run commands with sudo.</param>
/// <param name="Summary">What the agent said, or why it failed.</param>
public sealed record ReadyResult(bool Ready, string Summary);
