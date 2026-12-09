namespace Markwardt.AutoSystem;

/// <summary>Output of the close_app tool.</summary>
/// <param name="Closed">Whether an application with that identifier was found.</param>
public sealed record CloseAppOutput(bool Closed);
