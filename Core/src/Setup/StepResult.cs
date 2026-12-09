namespace Markwardt.AutoSystem;

/// <summary>The agent's typed answer to a setup step.</summary>
/// <param name="Succeeded">True only when the step's verification passed.</param>
/// <param name="Summary">One or two sentences for the user.</param>
/// <param name="RebootRequired">True when the machine must restart before the next step.</param>
public sealed record StepResult(bool Succeeded, string Summary, bool RebootRequired);
