namespace Markwardt.ControlScript;

/// <summary>
/// Composes a <c>style</c> declaration with the styles it extends. Names are looked up where each declaration is written, so a base from another module keeps its own scope.
/// </summary>
internal interface IStyleComposer
{
    /// <summary>
    /// Composes a style.
    /// </summary>
    /// <param name="syntax">The declaration.</param>
    /// <param name="scope">The scope it is written in.</param>
    /// <returns>The merged style.</returns>
    /// <exception cref="ScriptException">A <c>ReferenceError</c> for a name that does not exist, a <c>TypeError</c> for a base that is not a named style, a <c>ValueError</c> for bases tied to different targets, or a <c>CycleError</c> when styles extend each other.</exception>
    StyleBlueprint Compose(StyleSyntax syntax, IScriptScope scope);
}

/// <inheritdoc />
/// <param name="catalog">Tells widgets from components.</param>
internal sealed class StyleComposer(IUiWidgetCatalog catalog) : IStyleComposer
{
    /// <inheritdoc />
    public StyleBlueprint Compose(StyleSyntax syntax, IScriptScope scope)
        => Compose(syntax, scope, []);

    private StyleBlueprint Compose(StyleSyntax syntax, IScriptScope scope, List<StyleSyntax> chain)
    {
        ScriptException.EnsureStack();
        string label = Label(syntax);
        if (chain.Any(item => ReferenceEquals(item, syntax)))
        {
            List<string> names = [.. chain.SkipWhile(item => !ReferenceEquals(item, syntax)).Append(syntax).Select(Label)];
            throw ScriptException.CycleError($"A cycle of style bases: {string.Join(" -> ", names)}", ListValue.Of(names.Select(name => (ScriptValue)new StringValue(name))));
        }

        chain.Add(syntax);
        SceneStyleTarget? target = syntax.ForWidget is null ? null : Target(syntax.ForWidget, scope);
        List<StyleRule> rules = [];
        foreach (QualifiedNameSyntax name in syntax.Extends)
        {
            StyleBlueprint inherited = Base(label, name.Name, scope, chain);
            if (inherited.Target is not null)
            {
                if (target is not null && target != inherited.Target)
                {
                    throw ScriptException.ValueError($"The style {label} is for {target} and cannot extend '{name.Name}', which is for {inherited.Target}");
                }

                target = inherited.Target;
            }

            rules.AddRange(inherited.Rules);
        }

        chain.RemoveAt(chain.Count - 1);
        AddOwn(rules, syntax.Items, label, scope);
        return new StyleBlueprint { Target = target, Rules = Latest(rules) };
    }

    private string Label(StyleSyntax syntax)
        => syntax.Name ?? $"for {syntax.ForWidget}";

    private StyleBlueprint Base(string label, string name, IScriptScope scope, List<StyleSyntax> chain)
        => scope.FindQualified(name) switch
        {
            EntityValue { Definition: StyleDefinition definition } when definition.Syntax.Name is not null => Compose(definition.Syntax, definition.Scope, chain),
            LocalStyleValue { Blueprint: { } blueprint } => blueprint,
            null => throw ScriptException.ReferenceError($"The style {label} extends '{name}', which does not exist"),
            ScriptValue other => throw ScriptException.TypeError($"The style {label} extends '{name}', which is a {other.TypeName} and not a named style"),
        };

    private SceneStyleTarget Target(string name, IScriptScope scope)
    {
        UiWidgetInfo? widget = name == "Window" ? catalog.Window : catalog.Find(name);
        if (widget is not null)
        {
            return new SceneStyleTarget { Kind = widget.Kind };
        }

        return scope.FindQualified(name) is EntityValue { Definition: ComponentDefinition component }
            ? new SceneStyleTarget { Component = component.Name, Module = component.ModulePath }
            : throw ScriptException.ReferenceError($"A style is for '{name}', which is neither a widget nor a component");
    }

    private void AddOwn(List<StyleRule> rules, IReadOnlyList<NodeItemSyntax> items, string owner, IScriptScope scope)
    {
        foreach (NodeItemSyntax item in items)
        {
            switch (item)
            {
                case PropertyItemSyntax property:
                    rules.Add(new StyleRule { State = null, Part = null, Property = property, Scope = scope, Owner = owner });
                    break;
                case StateBlockSyntax block:
                    rules.AddRange(block.Properties.Select(property => new StyleRule { State = StateOf(block.State), Part = null, Property = property, Scope = scope, Owner = owner }));
                    break;
                case PartBlockSyntax part:
                    foreach (NodeItemSyntax partItem in part.Items)
                    {
                        if (partItem is PropertyItemSyntax partProperty)
                        {
                            rules.Add(new StyleRule { State = null, Part = part.Name, Property = partProperty, Scope = scope, Owner = $"{owner}.{part.Name}" });
                        }
                        else if (partItem is StateBlockSyntax partState)
                        {
                            rules.AddRange(partState.Properties.Select(property => new StyleRule { State = StateOf(partState.State), Part = part.Name, Property = property, Scope = scope, Owner = $"{owner}.{part.Name}" }));
                        }
                    }

                    break;
            }
        }
    }

    private SceneState StateOf(VisualState state)
        => Enum.Parse<SceneState>(state.ToString());

    /// <summary>
    /// Keeps the last place of each rule, which a shared ancestor reaches more than once. Rules of one property from different declarations are all kept, because a null value shows the one beneath it.
    /// </summary>
    private List<StyleRule> Latest(List<StyleRule> rules)
    {
        HashSet<(PropertyItemSyntax, IScriptScope, string)> seen = [];
        List<StyleRule> kept = [];
        for (int index = rules.Count - 1; index >= 0; index--)
        {
            if (seen.Add((rules[index].Property, rules[index].Scope, rules[index].Owner)))
            {
                kept.Add(rules[index]);
            }
        }

        kept.Reverse();
        return kept;
    }
}
