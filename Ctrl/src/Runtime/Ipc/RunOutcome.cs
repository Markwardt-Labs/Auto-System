namespace Markwardt.ControlScript;

/// <summary>
/// The outcome of a <see cref="RunRequest" />.
/// </summary>
internal sealed record RunOutcome
{
    /// <summary>
    /// Gets the id of the started instance, or null when nothing was started.
    /// </summary>
    public string? Id { get; init; }

    /// <summary>
    /// Gets the diagnostics that stopped the file from starting.
    /// </summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; init; } = [];

    /// <summary>
    /// Gets the reason the file was not started when approval was declined or pending, or a usage problem such as arguments that do not fit <c>Main</c>.
    /// </summary>
    public string? Refusal { get; init; }

    /// <summary>
    /// Gets how the refusal maps to an exit code: 64 for usage, 77 for declined approval.
    /// </summary>
    public int RefusalCode { get; init; }

    /// <summary>
    /// Gets the usage text of <c>Main</c> when the arguments asked for help.
    /// </summary>
    public string? Usage { get; init; }

    /// <summary>
    /// Gets the instance exit code when the request waited.
    /// </summary>
    public int? ExitCode { get; init; }

    /// <summary>
    /// Gets the result of <c>Main</c> as JSON when the request waited.
    /// </summary>
    public JsonNode? Result { get; init; }

    /// <summary>
    /// Gets the uncaught error message of a failed instance when the request waited.
    /// </summary>
    public string? Error { get; init; }
}
