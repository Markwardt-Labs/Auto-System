namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Theme</c> global: reading a token reads the reactive cell of the active theme, so a binding that uses <c>Theme.Accent</c> updates when the theme changes.
/// </summary>
/// <param name="service">The theme service that maps a theme value to its tokens.</param>
/// <param name="active">The reactive cell holding the active theme value.</param>
internal sealed class ThemeTokensValue(UiThemeService service, IStateCell active) : TypeValue
{
    /// <inheritdoc />
    public override string Name => "Theme";

    /// <inheritdoc />
    public override string TypeName => "Theme";

    /// <inheritdoc />
    public override ScriptValue GetMember(string name)
        => service.Token(active.Value, name);
}
