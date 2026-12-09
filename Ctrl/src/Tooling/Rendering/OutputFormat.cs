namespace Markwardt.ControlScript;

/// <summary>
/// The output formats of the command line tools.
/// </summary>
internal enum OutputFormat
{
    /// <summary>
    /// Readable text with source lines and carets, the default on a terminal.
    /// </summary>
    Human,

    /// <summary>
    /// One exact line per item that costs few tokens, the default when output is piped.
    /// </summary>
    Compact,

    /// <summary>
    /// A JSON document with camelCase fields.
    /// </summary>
    Json,
}
