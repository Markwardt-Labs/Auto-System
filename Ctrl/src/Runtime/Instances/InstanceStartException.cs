namespace Markwardt.ControlScript;

/// <summary>
/// An instance could not be started. The command line maps <see cref="Failure"/> to its reply: diagnostics, exit code 77 for a declined approval, and so on.
/// </summary>
/// <param name="failure">Why the start failed.</param>
/// <param name="message">The description.</param>
/// <param name="diagnostics">The diagnostics behind it.</param>
internal sealed class InstanceStartException(InstanceStartFailure failure, string message, IReadOnlyList<Diagnostic> diagnostics) : Exception(message)
{
    /// <summary>
    /// Creates an exception without diagnostics.
    /// </summary>
    /// <param name="failure">Why the start failed.</param>
    /// <param name="message">The description.</param>
    public InstanceStartException(InstanceStartFailure failure, string message)
        : this(failure, message, [])
    {
    }

    /// <summary>
    /// Gets why the start failed.
    /// </summary>
    public InstanceStartFailure Failure { get; } = failure;

    /// <summary>
    /// Gets the diagnostics of a failed load or analysis.
    /// </summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; } = diagnostics;

    /// <summary>
    /// Gets or sets the instance that a singleton start reloaded instead.
    /// </summary>
    public IInstance? Existing { get; init; }
}
