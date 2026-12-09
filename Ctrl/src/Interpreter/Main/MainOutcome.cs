namespace Markwardt.ControlScript;

/// <summary>
/// How running <c>Main</c> ended.
/// </summary>
internal enum MainOutcome
{
    /// <summary>
    /// The program declares no <c>Main</c>.
    /// </summary>
    NoMain,

    /// <summary>
    /// <c>Main</c> ran to completion.
    /// </summary>
    Completed,

    /// <summary>
    /// <c>Exit</c> was called, which wins over any value <c>Main</c> returns.
    /// </summary>
    ExitRequested,

    /// <summary>
    /// <c>--help</c> was given: the usage text is the output and <c>Main</c> did not run.
    /// </summary>
    Help,

    /// <summary>
    /// The arguments did not fit the parameters: the usage text and the error are the output and <c>Main</c> did not run.
    /// </summary>
    UsageError,
}
