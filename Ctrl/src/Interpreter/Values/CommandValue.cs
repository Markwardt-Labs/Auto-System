namespace Markwardt.ControlScript;

/// <summary>
/// A shell command produced by a command literal, with interpolated values already quoted.
/// </summary>
/// <param name="text">The command text run with <c>/bin/sh -c</c>.</param>
internal sealed class CommandValue(string text) : ScriptValue
{
    /// <summary>
    /// Gets the command text.
    /// </summary>
    public string Text { get; } = text;

    /// <inheritdoc />
    public override string TypeName => "Command";

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other is CommandValue command && string.Equals(command.Text, Text, StringComparison.Ordinal);

    /// <inheritdoc />
    public override int ValueHash()
        => string.GetHashCode(Text, StringComparison.Ordinal);

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append('`').Append(Text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("`", "\\`", StringComparison.Ordinal)).Append('`');
}
