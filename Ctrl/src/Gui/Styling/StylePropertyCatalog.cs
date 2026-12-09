namespace Markwardt.ControlScript;

/// <summary>
/// Knows the style properties of the language, which of them inherit, and how raw values are converted to the canonical typed values the resolver reads.
/// </summary>
internal interface IStylePropertyCatalog
{
    /// <summary>
    /// Determines whether the name is a style property (or a shorthand of one).
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <returns>True for style properties.</returns>
    bool IsStyleProperty(string name);

    /// <summary>
    /// Determines whether a canonical style property inherits from the parent node.
    /// </summary>
    /// <param name="name">The canonical property name.</param>
    /// <returns>True for the text properties.</returns>
    bool IsInherited(string name);

    /// <summary>
    /// Converts a raw value and expands shorthands (<c>Padding</c>, <c>Gap</c>, ...) into canonical entries.
    /// </summary>
    /// <param name="name">The property name as written.</param>
    /// <param name="value">The raw value; null clears the property.</param>
    /// <returns>The canonical name and value pairs.</returns>
    /// <exception cref="ArgumentException">The value cannot be converted to the property type.</exception>
    IReadOnlyList<KeyValuePair<string, object?>> Normalize(string name, object? value);
}

/// <inheritdoc />
internal sealed class StylePropertyCatalog : IStylePropertyCatalog
{
    /// <summary>
    /// Initializes the catalog with every style property of the language.
    /// </summary>
    public StylePropertyCatalog()
    {
        foreach (string name in new[] { "Width", "Height", "MinimumWidth", "MaximumWidth", "MinimumHeight", "MaximumHeight", "Basis", "Top", "Right", "Bottom", "Left" })
        {
            converters[name] = ToLength;
        }

        foreach (string name in new[] { "AspectRatio", "Grow", "Shrink", "Opacity", "BorderWidth", "FontSize", "LineHeight", "LetterSpacing", "RowGap", "ColumnGap" })
        {
            converters[name] = value => ToNumber(value);
        }

        foreach (string side in new[] { "Top", "Right", "Bottom", "Left" })
        {
            converters["Padding" + side] = value => ToNumber(value);
            converters["Margin" + side] = value => ToNumber(value);
        }

        converters["StackOrder"] = value => (int)ToNumber(value);
        converters["FontWeight"] = ToFontWeight;
        converters["Wrap"] = value => value is bool flag ? flag : throw Invalid("Wrap", value);
        converters["Color"] = ToColor;
        converters["BorderColor"] = ToColor;
        converters["Background"] = ToFill;
        converters["Align"] = ToEnum<SceneAlignment>;
        converters["AlignSelf"] = ToEnum<SceneAlignment>;
        converters["Justify"] = ToEnum<SceneJustification>;
        converters["Position"] = ToEnum<ScenePositionMode>;
        converters["Overflow"] = ToEnum<SceneOverflowMode>;
        converters["Cursor"] = ToEnum<SceneCursorShape>;
        converters["FontStyle"] = ToEnum<SceneFontStyle>;
        converters["TextAlign"] = ToEnum<SceneTextAlignment>;
        converters["TextDecoration"] = ToEnum<SceneTextDecoration>;
        converters["CornerRadius"] = ToCornerRadii;
        converters["Shadow"] = ToShadows;
        converters["Font"] = ToFont;
        converters["Transition"] = ToTransition;

        shorthands["Gap"] = ["RowGap", "ColumnGap"];
        shorthands["PaddingHorizontal"] = ["PaddingLeft", "PaddingRight"];
        shorthands["PaddingVertical"] = ["PaddingTop", "PaddingBottom"];
        shorthands["MarginHorizontal"] = ["MarginLeft", "MarginRight"];
        shorthands["MarginVertical"] = ["MarginTop", "MarginBottom"];
        shorthands["Padding"] = ["PaddingTop", "PaddingRight", "PaddingBottom", "PaddingLeft"];
        shorthands["Margin"] = ["MarginTop", "MarginRight", "MarginBottom", "MarginLeft"];
    }

    private readonly Dictionary<string, Func<object?, object?>> converters = [];

    private readonly Dictionary<string, string[]> shorthands = [];

    private readonly HashSet<string> inherited = ["Color", "Font", "FontSize", "FontWeight", "FontStyle", "LineHeight", "TextAlign", "LetterSpacing", "TextDecoration"];

    /// <inheritdoc />
    public bool IsStyleProperty(string name)
        => converters.ContainsKey(name) || shorthands.ContainsKey(name);

    /// <inheritdoc />
    public bool IsInherited(string name)
        => inherited.Contains(name);

    /// <inheritdoc />
    public IReadOnlyList<KeyValuePair<string, object?>> Normalize(string name, object? value)
    {
        if (shorthands.TryGetValue(name, out string[]? targets))
        {
            object? converted = value is null ? null : ToShorthand(name, value, targets.Length);
            if (converted is null)
            {
                return [.. targets.Select(target => new KeyValuePair<string, object?>(target, null))];
            }

            double[] numbers = (double[])converted;
            return [.. targets.Select((target, index) => new KeyValuePair<string, object?>(target, numbers[numbers.Length == 1 ? 0 : index]))];
        }

        if (converters.TryGetValue(name, out Func<object?, object?>? converter))
        {
            return [new KeyValuePair<string, object?>(name, value is null ? null : converter(value))];
        }

        return [new KeyValuePair<string, object?>(name, value)];
    }

    private double[] ToShorthand(string name, object value, int count)
    {
        if (value is IEnumerable and not string)
        {
            double[] items = [.. ((IEnumerable)value).Cast<object?>().Select(ToNumber)];
            if (count == 4 && name is "Padding" or "Margin")
            {
                return items.Length switch
                {
                    1 => items,
                    2 => [items[0], items[1], items[0], items[1]],
                    4 => items,
                    _ => throw Invalid(name, value),
                };
            }

            return items.Length == 1 ? items : throw Invalid(name, value);
        }

        return [ToNumber(value)];
    }

    private ArgumentException Invalid(string name, object? value)
        => new($"'{value}' is not a valid value for {name}.");

    private double ToNumber(object? value)
        => value switch
        {
            double number => number,
            int number => number,
            long number => number,
            float number => number,
            decimal number => (double)number,
            string text when double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) => number,
            _ => throw Invalid("number", value),
        };

    private object? ToLength(object? value)
        => value switch
        {
            SceneLength length => length,
            string text when text.Equals("Automatic", StringComparison.OrdinalIgnoreCase) || text.Equals("Auto", StringComparison.OrdinalIgnoreCase) => default(SceneLength),
            string text when text.EndsWith('%') && double.TryParse(text.AsSpan(0, text.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out double percent) => SceneLength.OfPercent(percent),
            _ => (SceneLength)ToNumber(value),
        };

    private object? ToColor(object? value)
        => value switch
        {
            SceneColor color => color,
            string text => SceneColor.Parse(text),
            _ => throw Invalid("color", value),
        };

    private object? ToFill(object? value)
        => value switch
        {
            SceneGradient gradient => gradient,
            _ => ToColor(value),
        };

    private object? ToFontWeight(object? value)
    {
        if (value is string text)
        {
            return text switch
            {
                "Thin" => 100,
                "Light" => 300,
                "Normal" => 400,
                "Medium" => 500,
                "SemiBold" => 600,
                "Bold" => 700,
                "Black" => 900,
                _ => (int)ToNumber(text),
            };
        }

        return Math.Clamp((int)ToNumber(value), 100, 900);
    }

    private object? ToCornerRadii(object? value)
    {
        if (value is SceneCornerRadii radii)
        {
            return radii;
        }

        if (value is IEnumerable and not string)
        {
            double[] items = [.. ((IEnumerable)value).Cast<object?>().Select(ToNumber)];
            return items.Length switch
            {
                1 => SceneCornerRadii.Uniform(items[0]),
                4 => new SceneCornerRadii(items[0], items[1], items[2], items[3]),
                _ => throw Invalid("CornerRadius", value),
            };
        }

        return SceneCornerRadii.Uniform(ToNumber(value));
    }

    private object? ToShadows(object? value)
        => value switch
        {
            SceneShadow shadow => (IReadOnlyList<SceneShadow>)[shadow],
            IEnumerable<SceneShadow> shadows => (IReadOnlyList<SceneShadow>)[.. shadows],
            _ => throw Invalid("Shadow", value),
        };

    private object? ToFont(object? value)
        => value switch
        {
            string family => (IReadOnlyList<string>)[family],
            IEnumerable<string> families => (IReadOnlyList<string>)[.. families],
            IEnumerable items => (IReadOnlyList<string>)[.. items.Cast<object?>().Select(item => item?.ToString() ?? string.Empty)],
            _ => throw Invalid("Font", value),
        };

    private object? ToTransition(object? value)
    {
        if (value is SceneTransition transition)
        {
            return transition;
        }

        if (value is IEnumerable and not string)
        {
            object?[] items = [.. ((IEnumerable)value).Cast<object?>()];
            return items.Length switch
            {
                1 => new SceneTransition(ToNumber(items[0])),
                2 => new SceneTransition(ToNumber(items[0]), (SceneEasing)ToEnum<SceneEasing>(items[1])!),
                _ => throw Invalid("Transition", value),
            };
        }

        return new SceneTransition(ToNumber(value));
    }

    private object? ToEnum<TEnum>(object? value)
        where TEnum : struct, Enum
    {
        if (value is TEnum member)
        {
            return member;
        }

        string text = value?.ToString() ?? string.Empty;
        text = text[(text.LastIndexOf('.') + 1)..];
        return Enum.TryParse(text, true, out TEnum parsed) ? parsed : throw Invalid(typeof(TEnum).Name, value);
    }
}
