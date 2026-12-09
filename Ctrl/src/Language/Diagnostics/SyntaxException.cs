namespace Markwardt.ControlScript;

/// <summary>
/// Stops the lexer or parser at the first error of a construct. It never leaves the front end: the parse entry point turns it into a diagnostic.
/// </summary>
/// <param name="diagnostic">The reported problem.</param>
internal sealed class SyntaxException(Diagnostic diagnostic) : Exception(diagnostic.Message)
{
    /// <summary>
    /// Gets the reported problem.
    /// </summary>
    public Diagnostic Diagnostic { get; } = diagnostic;
}
