namespace Markwardt.ControlScript;

/// <summary>
/// Parses freedesktop <c>.desktop</c> files.
/// </summary>
internal interface IDesktopEntryParser
{
    /// <summary>
    /// Parses the <c>[Desktop Entry]</c> group of a file.
    /// </summary>
    /// <param name="id">The desktop entry id.</param>
    /// <param name="path">The file path.</param>
    /// <param name="text">The file content.</param>
    /// <param name="locales">The locales to prefer for names, most specific first, such as <c>de_DE</c> then <c>de</c>.</param>
    /// <returns>The entry, or <see langword="null" /> when the file is not an application entry.</returns>
    DesktopEntry? Parse(string id, string path, string text, IReadOnlyList<string> locales);
}

/// <inheritdoc />
internal sealed class DesktopEntryParser : IDesktopEntryParser
{
    private string Unescape(string value, bool forList = false)
    {
        if (!value.Contains('\\', StringComparison.Ordinal))
        {
            return value;
        }

        StringBuilder builder = new();
        for (int index = 0; index < value.Length; index++)
        {
            if (value[index] == '\\' && index + 1 < value.Length)
            {
                index++;
                if (forList && value[index] == ';')
                {
                    builder.Append('\\');
                }

                builder.Append(value[index] switch { 's' => ' ', 'n' => '\n', 't' => '\t', 'r' => '\r', _ => value[index] });
            }
            else
            {
                builder.Append(value[index]);
            }
        }

        return builder.ToString();
    }

    private IReadOnlyList<string> List(string value)
    {
        List<string> items = [];
        StringBuilder item = new();
        for (int index = 0; index < value.Length; index++)
        {
            if (value[index] == '\\' && index + 1 < value.Length && value[index + 1] == ';')
            {
                item.Append(';');
                index++;
            }
            else if (value[index] == ';')
            {
                items.Add(item.ToString());
                item.Clear();
            }
            else
            {
                item.Append(value[index]);
            }
        }

        if (item.Length > 0)
        {
            items.Add(item.ToString());
        }

        return [.. items.Where(entry => entry.Length > 0)];
    }

    private string Localized(Dictionary<string, string> values, string key, IReadOnlyList<string> locales)
    {
        foreach (string locale in locales)
        {
            if (values.TryGetValue($"{key}[{locale}]", out string? found) && found.Length > 0)
            {
                return Unescape(found);
            }
        }

        return Unescape(values.GetValueOrDefault(key, string.Empty));
    }

    /// <inheritdoc />
    public DesktopEntry? Parse(string id, string path, string text, IReadOnlyList<string> locales)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        bool inside = false;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            if (line[0] == '[')
            {
                inside = line == "[Desktop Entry]";
                continue;
            }

            int equals = line.IndexOf('=', StringComparison.Ordinal);
            if (!inside || equals <= 0)
            {
                continue;
            }

            string key = line[..equals].Trim();
            values.TryAdd(key, line[(equals + 1)..].TrimStart());
        }

        if (values.GetValueOrDefault("Type") != "Application")
        {
            return null;
        }

        string name = Localized(values, "Name", locales);
        if (name.Length == 0)
        {
            return null;
        }

        bool Flag(string key)
            => values.GetValueOrDefault(key) == "true";

        string Text(string key)
            => Unescape(values.GetValueOrDefault(key, string.Empty));

        IReadOnlyList<string> Items(string key)
            => List(Unescape(values.GetValueOrDefault(key, string.Empty), true));

        return new DesktopEntry
        {
            Id = id,
            FilePath = path,
            Name = name,
            Comment = Localized(values, "Comment", locales),
            Icon = Text("Icon"),
            Exec = Text("Exec"),
            TryExec = Text("TryExec"),
            WorkingDirectory = Text("Path"),
            StartupWindowClass = Text("StartupWMClass"),
            Terminal = Flag("Terminal"),
            NoDisplay = Flag("NoDisplay"),
            Hidden = Flag("Hidden"),
            DbusActivatable = Flag("DBusActivatable"),
            OnlyShowIn = Items("OnlyShowIn"),
            NotShowIn = Items("NotShowIn"),
        };
    }
}
