namespace Markwardt.AutoSystem;

/// <summary>Input of the complete_session tool.</summary>
/// <param name="Reason">Why the session is complete, in a few words.</param>
public sealed record CompleteSessionInput(string? Reason = null);
