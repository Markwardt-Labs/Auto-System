namespace Markwardt.ControlScript;

/// <summary>
/// Checks the styling of a scene for the mistakes the analyzer reports as <c>E0416</c>: a named style used on the wrong widget, and a part block that is not a part of its widget.
/// </summary>
internal interface IStyleValidator
{
    /// <summary>
    /// Checks a part name against a widget kind.
    /// </summary>
    /// <param name="kind">The widget kind that the part block is written in.</param>
    /// <param name="part">The part name.</param>
    /// <returns>Null when the part exists, else the diagnostic listing the parts that do.</returns>
    StyleDiagnostic? ValidatePart(SceneWidgetKind kind, string part);

    /// <summary>
    /// Checks that a style restricted with <c>for</c> is listed on a widget it may style.
    /// </summary>
    /// <param name="style">The style.</param>
    /// <param name="node">The node that lists the style.</param>
    /// <returns>Null when the style may be used, else the diagnostic.</returns>
    StyleDiagnostic? ValidateUse(SceneStyle style, SceneNode node);

    /// <summary>
    /// Checks the part blocks of a style tied to a widget kind.
    /// </summary>
    /// <param name="style">The style.</param>
    /// <returns>The diagnostics, empty when every part block is valid or the style is tied to a component or nothing.</returns>
    IReadOnlyList<StyleDiagnostic> ValidateStyle(SceneStyle style);

    /// <summary>
    /// Checks every node of a tree: the styles it lists, its part blocks, and the local type styles it declares.
    /// </summary>
    /// <param name="root">The root of the tree.</param>
    /// <param name="sheet">The top-level styles to check as well, or null.</param>
    /// <param name="theme">The theme whose type styles to check as well, or null.</param>
    /// <returns>The diagnostics in tree order.</returns>
    IReadOnlyList<StyleDiagnostic> Validate(SceneNode root, SceneStyleSheet? sheet = null, SceneTheme? theme = null);
}

/// <inheritdoc />
internal sealed class StyleValidator(IStylePartCatalog catalog) : IStyleValidator
{
    /// <inheritdoc />
    public StyleDiagnostic? ValidatePart(SceneWidgetKind kind, string part)
        => catalog.IsPart(kind, part)
            ? null
            : new StyleDiagnostic
            {
                Code = "E0416",
                Subject = kind.ToString(),
                Message = catalog.PartsOf(kind).Count == 0
                    ? $"'{part}' is not a part of {kind}, which has no parts."
                    : $"'{part}' is not a part of {kind}. The parts are {string.Join(", ", catalog.PartsOf(kind))}.",
                Candidates = catalog.PartsOf(kind),
            };

    /// <inheritdoc />
    public StyleDiagnostic? ValidateUse(SceneStyle style, SceneNode node)
    {
        if (style.Target is null || style.Target.Matches(node))
        {
            return null;
        }

        return new StyleDiagnostic
        {
            Code = "E0416",
            Subject = style.Name,
            Message = $"The style '{style.Name}' is for {style.Target} and cannot be used on a {node.ComponentName ?? node.Kind.ToString()}.",
            Candidates = [style.Target.ToString()],
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<StyleDiagnostic> ValidateStyle(SceneStyle style)
        => style.Target?.Kind is SceneWidgetKind kind
            ? [.. style.Parts.Keys.Select(part => ValidatePart(kind, part)).OfType<StyleDiagnostic>()]
            : [];

    /// <inheritdoc />
    public IReadOnlyList<StyleDiagnostic> Validate(SceneNode root, SceneStyleSheet? sheet = null, SceneTheme? theme = null)
    {
        List<StyleDiagnostic> result = [];
        foreach (SceneStyle style in (theme?.EffectiveTypeStyles ?? []).Concat(sheet?.TypeStyles ?? []))
        {
            result.AddRange(ValidateStyle(style));
        }

        foreach (SceneNode node in root.Descendants())
        {
            foreach (SceneStyle style in node.LocalStyles)
            {
                result.AddRange(ValidateStyle(style));
            }

            foreach (SceneStyle style in node.Styles)
            {
                StyleDiagnostic? use = ValidateUse(style, node);
                if (use is not null)
                {
                    result.Add(use);
                }
            }

            foreach (string part in node.PartStyles.Keys)
            {
                StyleDiagnostic? problem = ValidatePart(node.Kind, part);
                if (problem is not null)
                {
                    result.Add(problem);
                }
            }
        }

        return result;
    }
}
