namespace Markwardt.ControlScript;

/// <summary>
/// Builds the script expression that calls a function with JSON arguments, so a call into a file that is not running can be evaluated in a throwaway instance that imports it.
/// </summary>
internal interface IScriptCallBuilder
{
    /// <summary>
    /// Builds <c>Function(Json.Parse("..."), ...)</c>, which passes every argument through a string literal that cannot be interpolated or terminated early.
    /// </summary>
    /// <param name="function">The function name.</param>
    /// <param name="arguments">The arguments as JSON.</param>
    /// <returns>The expression text.</returns>
    /// <exception cref="IpcException">The function name is not a plain identifier.</exception>
    string Build(string function, IReadOnlyList<JsonNode?> arguments);
}

/// <inheritdoc />
internal sealed class ScriptCallBuilder : IScriptCallBuilder
{
    private readonly JsonSerializerOptions options = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly Regex identifier = new("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

    /// <inheritdoc />
    public string Build(string function, IReadOnlyList<JsonNode?> arguments)
    {
        if (!identifier.IsMatch(function))
        {
            throw new IpcException(IpcErrorCode.InvalidParams, $"'{function}' is not a function name", "ValueError");
        }

        return $"{function}({string.Join(", ", arguments.Select(argument => $"Json.Parse({Literal(argument?.ToJsonString(options) ?? "null")})"))})";
    }

    private string Literal(string text)
    {
        StringBuilder builder = new("\"");
        foreach (char character in text)
        {
            switch (character)
            {
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '"':
                    builder.Append("\\\"");
                    break;
                case '{':
                    builder.Append("\\{");
                    break;
                case '}':
                    builder.Append("\\}");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                case < ' ':
                    builder.Append("\\u{").Append(((int)character).ToString("X", CultureInfo.InvariantCulture)).Append('}');
                    break;
                default:
                    builder.Append(character);
                    break;
            }
        }

        return builder.Append('"').ToString();
    }
}
