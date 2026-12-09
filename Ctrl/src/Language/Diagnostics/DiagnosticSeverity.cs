namespace Markwardt.ControlScript;

/// <summary>
/// How serious a diagnostic is.
/// </summary>
internal enum DiagnosticSeverity
{
    /// <summary>
    /// The script is invalid.
    /// </summary>
    Error,

    /// <summary>
    /// The script is valid but likely wrong.
    /// </summary>
    Warning,
}
