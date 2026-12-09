namespace Markwardt.ControlScript;

/// <summary>
/// Turns the <c>Exec</c> value of a desktop entry into an argument list, without a shell.
/// </summary>
internal interface IExecLine
{
    /// <summary>
    /// Splits an <c>Exec</c> value following the desktop entry specification and expands its field codes: file and URL codes (<c>%f</c>, <c>%F</c>, <c>%u</c>, <c>%U</c>) and deprecated codes are dropped, <c>%i</c> becomes <c>--icon</c> and the icon, <c>%c</c> the name, <c>%k</c> the file path and <c>%%</c> a percent sign.
    /// </summary>
    /// <param name="exec">The value, after the general string unescaping.</param>
    /// <param name="entry">The entry that supplies the expansions.</param>
    /// <returns>The program and its arguments, or <see langword="null" /> when the value is empty, has an unterminated quote or an unknown field code.</returns>
    IReadOnlyList<string>? Parse(string exec, DesktopEntry entry);
}

/// <inheritdoc />
internal sealed class ExecLine : IExecLine
{
    private readonly string dropped = "fFuUdDnNvm";

    private List<(string Text, bool Quoted)>? Split(string exec)
    {
        List<(string Text, bool Quoted)> tokens = [];
        StringBuilder current = new();
        bool inQuotes = false;
        bool started = false;
        bool quotedAny = false;
        for (int index = 0; index < exec.Length; index++)
        {
            char character = exec[index];
            if (inQuotes)
            {
                if (character == '\\' && index + 1 < exec.Length && exec[index + 1] is '"' or '`' or '$' or '\\')
                {
                    current.Append(exec[++index]);
                }
                else if (character == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    current.Append(character);
                }
            }
            else if (character == '"')
            {
                inQuotes = true;
                started = true;
                quotedAny = true;
            }
            else if (character is ' ' or '\t')
            {
                if (started)
                {
                    tokens.Add((current.ToString(), quotedAny));
                    current.Clear();
                    started = false;
                    quotedAny = false;
                }
            }
            else
            {
                current.Append(character);
                started = true;
            }
        }

        if (inQuotes)
        {
            return null;
        }

        if (started)
        {
            tokens.Add((current.ToString(), quotedAny));
        }

        return tokens;
    }

    private string? Expand(string token, DesktopEntry entry)
    {
        StringBuilder builder = new();
        for (int index = 0; index < token.Length; index++)
        {
            if (token[index] != '%')
            {
                builder.Append(token[index]);
                continue;
            }

            if (index + 1 >= token.Length)
            {
                return null;
            }

            char code = token[++index];
            if (code == '%')
            {
                builder.Append('%');
            }
            else if (code == 'c')
            {
                builder.Append(entry.Name);
            }
            else if (code == 'k')
            {
                builder.Append(entry.FilePath);
            }
            else if (!dropped.Contains(code, StringComparison.Ordinal) && code != 'i')
            {
                return null;
            }
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    public IReadOnlyList<string>? Parse(string exec, DesktopEntry entry)
    {
        List<(string Text, bool Quoted)>? tokens = Split(exec);
        if (tokens is null || tokens.Count == 0)
        {
            return null;
        }

        List<string> arguments = [];
        foreach ((string text, bool quoted) in tokens)
        {
            if (text == "%i" && !quoted)
            {
                if (entry.Icon.Length > 0)
                {
                    arguments.Add("--icon");
                    arguments.Add(entry.Icon);
                }

                continue;
            }

            string? expanded = Expand(text, entry);
            if (expanded is null)
            {
                return null;
            }

            if (expanded.Length == 0 && text.Length > 0 && !quoted)
            {
                continue;
            }

            arguments.Add(expanded);
        }

        return arguments.Count == 0 || arguments[0].Length == 0 ? null : arguments;
    }
}
