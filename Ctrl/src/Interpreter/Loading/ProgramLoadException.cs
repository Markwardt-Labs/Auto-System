namespace Markwardt.ControlScript;

/// <summary>
/// A program could not be loaded: a file is missing or unreadable, has syntax errors, an import cannot be resolved, imports form a cycle or declared names collide.
/// </summary>
/// <param name="message">The description, with locations.</param>
/// <param name="diagnostics">The diagnostics behind it, such as the syntax errors of a module.</param>
internal sealed class ProgramLoadException(string message, IReadOnlyList<Diagnostic> diagnostics) : Exception(message)
{
    /// <summary>
    /// Creates an exception without diagnostics.
    /// </summary>
    /// <param name="message">The description.</param>
    public ProgramLoadException(string message)
        : this(message, [])
    {
    }

    /// <summary>
    /// Gets the diagnostics behind the failure.
    /// </summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; } = diagnostics;

    /// <summary>
    /// Gets the files the load had reached, including imports it looked for and did not find: changing any of them may make the load succeed.
    /// </summary>
    public IReadOnlyList<string> Files { get; set; } = [];
}
