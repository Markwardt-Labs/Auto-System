namespace Markwardt.ControlScript;

/// <summary>
/// A built-in theme (<c>Dark</c> or <c>Light</c>): an opaque value the GUI layer resolves to tokens, compared by identity.
/// </summary>
/// <param name="name">The theme name.</param>
internal sealed class ThemeValue(string name) : HandleValue
{
    /// <summary>
    /// Gets the theme name.
    /// </summary>
    public string Name { get; } = name;

    /// <inheritdoc />
    public override string TypeName => "Theme";

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append("<Theme ").Append(Name).Append('>');
}
