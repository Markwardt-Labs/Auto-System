namespace Markwardt.ControlScript;

/// <summary>
/// A problem found in a source text, with a stable code, a precise location and optional suggested fixes.
/// </summary>
internal sealed record Diagnostic
{
    /// <summary>
    /// A syntax error that has no more specific code, such as an unexpected token.
    /// </summary>
    public static readonly string SyntaxError = "E0100";

    /// <summary>
    /// A brace or semicolon where a block or the end of a statement is expected.
    /// </summary>
    public static readonly string BraceOrSemicolon = "E0101";

    /// <summary>
    /// A tab in indentation.
    /// </summary>
    public static readonly string TabIndentation = "E0102";

    /// <summary>
    /// A line indented deeper than the previous line when that line does not open a block.
    /// </summary>
    public static readonly string UnexpectedIndent = "E0103";

    /// <summary>
    /// A line that dedents to a level no enclosing block uses.
    /// </summary>
    public static readonly string InconsistentDedent = "E0104";

    /// <summary>
    /// An invalid or unterminated literal, escape, comment or character.
    /// </summary>
    public static readonly string InvalidLiteral = "E0105";

    /// <summary>
    /// An unmatched or unclosed bracket.
    /// </summary>
    public static readonly string UnmatchedBracket = "E0106";

    /// <summary>
    /// `private` used anywhere but on a top level item.
    /// </summary>
    public static readonly string MisplacedPrivate = "E0409";

    /// <summary>
    /// A record with more than one `key` field.
    /// </summary>
    public static readonly string DuplicateKey = "E0419";

    /// <summary>
    /// The `await`, `async` or `spawn` habit from other languages.
    /// </summary>
    public static readonly string AwaitHabit = "E0415";

    /// <summary>
    /// The stable code, `E` for errors and `W` for warnings followed by four digits.
    /// </summary>
    public required string Code { get; init; }

    /// <summary>
    /// The severity.
    /// </summary>
    public DiagnosticSeverity Severity { get; init; } = DiagnosticSeverity.Error;

    /// <summary>
    /// The message describing the problem.
    /// </summary>
    public required string Message { get; init; }

    /// <summary>
    /// The range the problem is reported at.
    /// </summary>
    public required SourceSpan Span { get; init; }

    /// <summary>
    /// A short suggestion for repairing the problem, if there is one.
    /// </summary>
    public string? Hint { get; init; }

    /// <summary>
    /// The suggested fixes, empty when there is none.
    /// </summary>
    public IReadOnlyList<DiagnosticFix> Fixes { get; init; } = [];

    /// <inheritdoc />
    public override string ToString()
        => $"{Span}: {(Severity == DiagnosticSeverity.Error ? "error" : "warning")} {Code}: {Message}";
}
