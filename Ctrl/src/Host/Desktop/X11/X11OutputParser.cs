namespace Markwardt.ControlScript;

/// <summary>
/// Parses the text the X11 command line tools write.
/// </summary>
internal interface IX11OutputParser
{
    /// <summary>
    /// Parses <c>wmctrl -lpGx</c> output.
    /// </summary>
    /// <param name="output">The tool output.</param>
    /// <returns>One window per line, with the class name left as <c>instance.Class</c> in <see cref="DesktopWindowInfo.ApplicationName"/>.</returns>
    IReadOnlyList<DesktopWindowInfo> ParseWindows(string output);

    /// <summary>
    /// Parses <c>xprop</c> output into property values.
    /// </summary>
    /// <param name="output">The tool output.</param>
    /// <returns>The property names with their value text; properties reported as not found are left out.</returns>
    IReadOnlyDictionary<string, string> ParseProperties(string output);

    /// <summary>
    /// Splits a list value of <c>xprop</c> into its items.
    /// </summary>
    /// <param name="value">A value such as <c>"a", "b"</c> or <c>X, Y</c>.</param>
    /// <returns>The items without quotes.</returns>
    IReadOnlyList<string> ParseList(string value);

    /// <summary>
    /// Reads the window id out of an <c>xprop</c> window property such as <c>_NET_ACTIVE_WINDOW</c>.
    /// </summary>
    /// <param name="value">The value text, such as <c>window id # 0x4200003</c>.</param>
    /// <returns>The numeric id, or <see langword="null" /> when none is set.</returns>
    long? ParseWindowId(string value);

    /// <summary>
    /// Parses <c>xrandr --query</c> output.
    /// </summary>
    /// <param name="output">The tool output.</param>
    /// <returns>The connected displays that have a geometry.</returns>
    IReadOnlyList<DesktopDisplayInfo> ParseDisplays(string output);

    /// <summary>
    /// Parses <c>xwininfo -root</c> output.
    /// </summary>
    /// <param name="output">The tool output.</param>
    /// <returns>The size of the root window, or <see langword="null" /> when it is not there.</returns>
    DesktopDisplayInfo? ParseRootWindow(string output);

    /// <summary>
    /// Parses <c>xdotool getmouselocation --shell</c> output.
    /// </summary>
    /// <param name="output">The tool output.</param>
    /// <returns>The position, or <see langword="null" /> when it is not there.</returns>
    DesktopPoint? ParsePointer(string output);

    /// <summary>
    /// Converts a window identifier to a number.
    /// </summary>
    /// <param name="identifier">Hexadecimal with <c>0x</c> or decimal digits.</param>
    /// <returns>The number, or <see langword="null" /> when the text is not an identifier.</returns>
    long? ParseIdentifier(string identifier);
}

/// <inheritdoc />
internal sealed class X11OutputParser : IX11OutputParser
{
    private readonly Regex window = new(@"^(0x[0-9a-fA-F]+)\s+(-?\d+)\s+(-?\d+)\s+(-?\d+)\s+(-?\d+)\s+(\d+)\s+(\d+)\s+(\S+)\s+(\S+)\s?(.*)$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private readonly Regex property = new(@"^([A-Za-z_0-9]+)(?:\([^)]*\))?\s*(?:=|:)\s*(.*)$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private readonly Regex display = new(@"^(\S+)\s+connected(\s+primary)?\s+(\d+)x(\d+)\+(-?\d+)\+(-?\d+)", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <inheritdoc />
    public IReadOnlyList<DesktopWindowInfo> ParseWindows(string output)
    {
        List<DesktopWindowInfo> windows = [];
        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            Match match = window.Match(line.TrimEnd('\r'));
            if (!match.Success)
            {
                continue;
            }

            windows.Add(new DesktopWindowInfo
            {
                Identifier = match.Groups[1].Value,
                ProcessId = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture),
                X = int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture),
                Y = int.Parse(match.Groups[5].Value, CultureInfo.InvariantCulture),
                Width = int.Parse(match.Groups[6].Value, CultureInfo.InvariantCulture),
                Height = int.Parse(match.Groups[7].Value, CultureInfo.InvariantCulture),
                ApplicationName = match.Groups[8].Value,
                Title = match.Groups[10].Value,
            });
        }

        return windows;
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> ParseProperties(string output)
    {
        Dictionary<string, string> result = new(StringComparer.Ordinal);
        string? current = null;
        foreach (string raw in output.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length == 0)
            {
                continue;
            }

            if (char.IsWhiteSpace(line[0]) && current is not null && result.ContainsKey(current))
            {
                result[current] += "\n" + line.Trim();
                continue;
            }

            Match match = property.Match(line);
            if (!match.Success)
            {
                current = null;
                continue;
            }

            string name = match.Groups[1].Value;
            string value = match.Groups[2].Value;
            if (value.Contains("not found.", StringComparison.Ordinal) || value.StartsWith("no such atom", StringComparison.Ordinal))
            {
                current = null;
                continue;
            }

            current = name;
            result[name] = value;
        }

        return result;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> ParseList(string value)
    {
        List<string> items = [];
        StringBuilder item = new();
        bool quoted = false;
        bool escaped = false;
        foreach (char character in value)
        {
            if (escaped)
            {
                item.Append(character);
                escaped = false;
            }
            else if (quoted && character == '\\')
            {
                escaped = true;
            }
            else if (character == '"')
            {
                quoted = !quoted;
            }
            else if (character == ',' && !quoted)
            {
                items.Add(item.ToString().Trim());
                item.Clear();
            }
            else
            {
                item.Append(character);
            }
        }

        if (item.Length > 0 || items.Count > 0)
        {
            items.Add(item.ToString().Trim());
        }

        return items;
    }

    /// <inheritdoc />
    public long? ParseWindowId(string value)
    {
        int index = value.LastIndexOf("0x", StringComparison.OrdinalIgnoreCase);
        return index >= 0 && long.TryParse(value.AsSpan(index + 2).Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long id) && id != 0 ? id : null;
    }

    /// <inheritdoc />
    public IReadOnlyList<DesktopDisplayInfo> ParseDisplays(string output)
    {
        List<DesktopDisplayInfo> displays = [];
        foreach (string line in output.Split('\n'))
        {
            Match match = display.Match(line.TrimEnd('\r'));
            if (match.Success)
            {
                displays.Add(new DesktopDisplayInfo
                {
                    Name = match.Groups[1].Value,
                    IsPrimary = match.Groups[2].Success,
                    Width = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture),
                    Height = int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture),
                    X = int.Parse(match.Groups[5].Value, CultureInfo.InvariantCulture),
                    Y = int.Parse(match.Groups[6].Value, CultureInfo.InvariantCulture),
                });
            }
        }

        return displays.Count > 0 && !displays.Exists(item => item.IsPrimary) ? [displays[0] with { IsPrimary = true }, .. displays.Skip(1)] : displays;
    }

    /// <inheritdoc />
    public DesktopDisplayInfo? ParseRootWindow(string output)
    {
        int? width = null;
        int? height = null;
        foreach (string line in output.Split('\n'))
        {
            string trimmed = line.Trim();
            if (trimmed.StartsWith("Width:", StringComparison.Ordinal) && int.TryParse(trimmed["Width:".Length..].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedWidth))
            {
                width = parsedWidth;
            }
            else if (trimmed.StartsWith("Height:", StringComparison.Ordinal) && int.TryParse(trimmed["Height:".Length..].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedHeight))
            {
                height = parsedHeight;
            }
        }

        return width is int w && height is int h ? new DesktopDisplayInfo { Name = "Screen", Width = w, Height = h, IsPrimary = true } : null;
    }

    /// <inheritdoc />
    public DesktopPoint? ParsePointer(string output)
    {
        int? x = null;
        int? y = null;
        foreach (string line in output.Split('\n'))
        {
            string trimmed = line.Trim();
            if (trimmed.StartsWith("X=", StringComparison.Ordinal) && int.TryParse(trimmed[2..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedX))
            {
                x = parsedX;
            }
            else if (trimmed.StartsWith("Y=", StringComparison.Ordinal) && int.TryParse(trimmed[2..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedY))
            {
                y = parsedY;
            }
        }

        return x is int px && y is int py ? new DesktopPoint(px, py) : null;
    }

    /// <inheritdoc />
    public long? ParseIdentifier(string identifier)
    {
        string text = identifier.Trim();
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return long.TryParse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long hex) && hex > 0 ? hex : null;
        }

        return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long number) && number > 0 ? number : null;
    }
}
