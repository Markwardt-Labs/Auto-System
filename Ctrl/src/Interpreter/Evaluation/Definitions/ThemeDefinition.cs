namespace Markwardt.ControlScript;

/// <summary>
/// A theme with its tokens and type styles.
/// </summary>
internal sealed record ThemeDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Theme";

    /// <summary>
    /// Gets the declaration, which the runtime layer instantiates.
    /// </summary>
    public required ThemeSyntax Syntax { get; init; }
}
