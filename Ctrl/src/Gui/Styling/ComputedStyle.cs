namespace Markwardt.ControlScript;

/// <summary>
/// The fully resolved style of a node after the cascade.
/// </summary>
internal sealed record ComputedStyle
{
    /// <summary>
    /// Gets the width.
    /// </summary>
    public SceneLength Width { get; init; }

    /// <summary>
    /// Gets the height.
    /// </summary>
    public SceneLength Height { get; init; }

    /// <summary>
    /// Gets the minimum width.
    /// </summary>
    public SceneLength MinimumWidth { get; init; }

    /// <summary>
    /// Gets the maximum width.
    /// </summary>
    public SceneLength MaximumWidth { get; init; }

    /// <summary>
    /// Gets the minimum height.
    /// </summary>
    public SceneLength MinimumHeight { get; init; }

    /// <summary>
    /// Gets the maximum height.
    /// </summary>
    public SceneLength MaximumHeight { get; init; }

    /// <summary>
    /// Gets the width to height ratio, or 0 for none.
    /// </summary>
    public double AspectRatio { get; init; }

    /// <summary>
    /// Gets the flex grow factor.
    /// </summary>
    public double Grow { get; init; }

    /// <summary>
    /// Gets the flex shrink factor.
    /// </summary>
    public double Shrink { get; init; } = 1;

    /// <summary>
    /// Gets the flex basis.
    /// </summary>
    public SceneLength Basis { get; init; }

    /// <summary>
    /// Gets the cross axis alignment of the children.
    /// </summary>
    public SceneAlignment Align { get; init; } = SceneAlignment.Stretch;

    /// <summary>
    /// Gets the alignment of this node itself, overriding its parent's <see cref="Align" />.
    /// </summary>
    public SceneAlignment? AlignSelf { get; init; }

    /// <summary>
    /// Gets the main axis distribution.
    /// </summary>
    public SceneJustification Justify { get; init; } = SceneJustification.Start;

    /// <summary>
    /// Gets a value indicating whether children wrap onto new lines.
    /// </summary>
    public bool Wrap { get; init; }

    /// <summary>
    /// Gets the gap between rows.
    /// </summary>
    public double RowGap { get; init; }

    /// <summary>
    /// Gets the gap between columns.
    /// </summary>
    public double ColumnGap { get; init; }

    /// <summary>
    /// Gets the padding.
    /// </summary>
    public SceneInsets Padding { get; init; }

    /// <summary>
    /// Gets the margin.
    /// </summary>
    public SceneInsets Margin { get; init; }

    /// <summary>
    /// Gets the positioning mode.
    /// </summary>
    public ScenePositionMode Position { get; init; }

    /// <summary>
    /// Gets the top offset of an absolute node.
    /// </summary>
    public SceneLength Top { get; init; }

    /// <summary>
    /// Gets the right offset of an absolute node.
    /// </summary>
    public SceneLength Right { get; init; }

    /// <summary>
    /// Gets the bottom offset of an absolute node.
    /// </summary>
    public SceneLength Bottom { get; init; }

    /// <summary>
    /// Gets the left offset of an absolute node.
    /// </summary>
    public SceneLength Left { get; init; }

    /// <summary>
    /// Gets the stacking order among siblings.
    /// </summary>
    public int StackOrder { get; init; }

    /// <summary>
    /// Gets the overflow mode.
    /// </summary>
    public SceneOverflowMode Overflow { get; init; }

    /// <summary>
    /// Gets the background color, or null when a gradient or nothing is used.
    /// </summary>
    public SceneColor? BackgroundColor { get; init; }

    /// <summary>
    /// Gets the background gradient.
    /// </summary>
    public SceneGradient? BackgroundGradient { get; init; }

    /// <summary>
    /// Gets the foreground color (the text color, and the fill of a progress bar).
    /// </summary>
    public SceneColor Color { get; init; } = SceneColor.Black;

    /// <summary>
    /// Gets the opacity from 0 to 1.
    /// </summary>
    public double Opacity { get; init; } = 1;

    /// <summary>
    /// Gets the corner radii.
    /// </summary>
    public SceneCornerRadii CornerRadius { get; init; }

    /// <summary>
    /// Gets the border width.
    /// </summary>
    public double BorderWidth { get; init; }

    /// <summary>
    /// Gets the border color.
    /// </summary>
    public SceneColor BorderColor { get; init; } = SceneColor.Transparent;

    /// <summary>
    /// Gets the shadows.
    /// </summary>
    public IReadOnlyList<SceneShadow> Shadows { get; init; } = [];

    /// <summary>
    /// Gets the cursor shape.
    /// </summary>
    public SceneCursorShape Cursor { get; init; }

    /// <summary>
    /// Gets the font families.
    /// </summary>
    public IReadOnlyList<string> Font { get; init; } = ["sans-serif"];

    /// <summary>
    /// Gets the font size.
    /// </summary>
    public double FontSize { get; init; } = 14;

    /// <summary>
    /// Gets the font weight.
    /// </summary>
    public int FontWeight { get; init; } = 400;

    /// <summary>
    /// Gets the font style.
    /// </summary>
    public SceneFontStyle FontStyle { get; init; }

    /// <summary>
    /// Gets the line height multiplier.
    /// </summary>
    public double LineHeight { get; init; } = 1.25;

    /// <summary>
    /// Gets the text alignment.
    /// </summary>
    public SceneTextAlignment TextAlign { get; init; }

    /// <summary>
    /// Gets the letter spacing.
    /// </summary>
    public double LetterSpacing { get; init; }

    /// <summary>
    /// Gets the text decoration.
    /// </summary>
    public SceneTextDecoration TextDecoration { get; init; }

    /// <summary>
    /// Gets the transition, or null for none.
    /// </summary>
    public SceneTransition? Transition { get; init; }

    /// <summary>
    /// Gets the computed styles of the parts of the widget by part name (<c>Thumb</c>), resolved with the same cascade as the node.
    /// </summary>
    public IReadOnlyDictionary<string, ComputedStyle> Parts { get; init; } = new Dictionary<string, ComputedStyle>();

    /// <summary>
    /// Gets, for each part, the states whose author-written blocks are applied right now.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<SceneState>> ActivePartStates { get; init; } = new Dictionary<string, IReadOnlyList<SceneState>>();

    /// <summary>
    /// Gets the border as insets.
    /// </summary>
    public SceneInsets Border => new(BorderWidth, BorderWidth, BorderWidth, BorderWidth);

    /// <summary>
    /// Gets the padding plus the border, the distance from the border box to the content box.
    /// </summary>
    public SceneInsets ContentInsets => Padding + Border;

    /// <summary>
    /// Gets the font settings for measuring and drawing text.
    /// </summary>
    public SceneTextStyle TextStyle => new()
    {
        Families = Font,
        Size = FontSize,
        Weight = FontWeight,
        Italic = FontStyle == SceneFontStyle.Italic,
        LetterSpacing = LetterSpacing,
        LineHeight = LineHeight,
    };

    /// <summary>
    /// Gets the computed style of a part.
    /// </summary>
    /// <param name="name">The part name.</param>
    /// <returns>The part style, or a style without box properties that only carries this style's text properties when the part was not resolved.</returns>
    public ComputedStyle Part(string name)
        => Parts.TryGetValue(name, out ComputedStyle? part)
            ? part
            : new ComputedStyle { Color = Color, Font = Font, FontSize = FontSize, FontWeight = FontWeight, FontStyle = FontStyle, LineHeight = LineHeight, TextAlign = TextAlign, LetterSpacing = LetterSpacing, TextDecoration = TextDecoration };
}
