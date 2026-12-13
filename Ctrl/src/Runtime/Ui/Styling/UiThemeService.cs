namespace Markwardt.ControlScript;

/// <summary>
/// The themes and styles of one instance: builds scene styles from <c>style</c> definitions, scene themes from <c>theme</c> definitions, holds the active theme as a reactive value (the <c>Theme</c> global) and applies <c>UserInterface.SetTheme</c> through the theme manager.
/// </summary>
internal interface IUiThemeService : IDisposable
{
    /// <summary>
    /// Occurs on the UI thread after the active theme or a style changed, so windows must be styled again.
    /// </summary>
    event Action? Changed;

    /// <summary>
    /// Gets the theme manager that styles every attached window.
    /// </summary>
    IThemeManager Manager { get; }

    /// <summary>
    /// Gets the top-level type styles.
    /// </summary>
    SceneStyleSheet Sheet { get; }

    /// <summary>
    /// Gets the active theme.
    /// </summary>
    SceneTheme Active { get; }

    /// <summary>
    /// Gets the value of the <c>Theme</c> global, which reads the active tokens reactively.
    /// </summary>
    ScriptValue Tokens { get; }

    /// <summary>
    /// Gets the theme value last given to <see cref="SetTheme"/>, the built-in dark one when none was.
    /// </summary>
    ScriptValue Chosen { get; }

    /// <summary>
    /// Makes the service work for a loaded program and defines the <c>Theme</c> global, so top-level code that runs while the program initializes can already read tokens and call <c>SetTheme</c>.
    /// </summary>
    /// <param name="program">The program.</param>
    void Attach(IScriptProgram program);

    /// <summary>
    /// Reads the top-level type styles of the modules whose styles apply (<see cref="IScriptProgram.StyleModules" />) into the style sheet, weakest first. Call it after the program was initialized, because styles may read top-level states.
    /// </summary>
    void Initialize();

    /// <summary>
    /// Activates a theme: a built-in theme value or a <c>theme</c> entity.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <exception cref="ScriptException">The value is not a theme.</exception>
    void SetTheme(ScriptValue theme);

    /// <summary>
    /// Resolves the value of a <c>Style</c> property entry to a scene style.
    /// </summary>
    /// <param name="value">A <c>style</c> entity or a local style value.</param>
    /// <returns>The style.</returns>
    /// <exception cref="ScriptException">The value is not a style.</exception>
    SceneStyle ResolveStyle(ScriptValue value);

    /// <summary>
    /// Builds the style of a <c>style</c> declaration written in a window or component body.
    /// </summary>
    /// <param name="syntax">The declaration.</param>
    /// <param name="scope">The scope it is written in.</param>
    /// <param name="own">Receives the bindings of the style so the owner can dispose them.</param>
    /// <returns>The style as the value its name has in that scope.</returns>
    LocalStyleValue BuildLocalStyle(StyleSyntax syntax, IScriptScope scope, Action<IDisposable> own);
}

/// <inheritdoc />
internal sealed class UiThemeService : IUiThemeService
{
    /// <summary>
    /// Creates the service.
    /// </summary>
    /// <param name="graph">The reactive graph of the instance.</param>
    /// <param name="catalog">The widget catalog.</param>
    /// <param name="converter">Converts script values to scene values.</param>
    /// <param name="classifier">Tells constants from bindings.</param>
    /// <param name="manager">The theme manager.</param>
    /// <param name="themes">The built-in themes.</param>
    /// <param name="ui">The UI thread.</param>
    /// <param name="errors">Receives binding errors.</param>
    /// <param name="composer">Merges a style with the styles it extends.</param>
    public UiThemeService(IReactiveGraph graph, IUiWidgetCatalog catalog, ISceneValueConverter converter, IExpressionClassifier classifier, IThemeManager manager, IThemeCatalog themes, IUiThread ui, IUiErrorSink errors, IStyleComposer composer)
    {
        this.graph = graph;
        this.catalog = catalog;
        this.converter = converter;
        this.classifier = classifier;
        Manager = manager;
        this.themes = themes;
        Active = themes.Dark;
        this.ui = ui;
        this.errors = errors;
        this.composer = composer;
        activeValue = graph.CreateState("Theme", new ThemeValue("Dark"));
        Tokens = new ThemeTokensValue(this, activeValue);
    }

    private readonly IReactiveGraph graph;
    private readonly IUiWidgetCatalog catalog;
    private readonly ISceneValueConverter converter;
    private readonly IExpressionClassifier classifier;
    private readonly IThemeCatalog themes;
    private readonly IUiThread ui;
    private readonly IUiErrorSink errors;
    private readonly IStateCell activeValue;
    private readonly Dictionary<Definition, SceneStyle> styles = [];
    private readonly Dictionary<Definition, SceneTheme> themeCache = [];
    private readonly List<IDisposable> owned = [];
    private readonly IStyleComposer composer;
    private readonly HashSet<ThemeDefinition> resolving = [];
    private IScriptProgram? program;
    private bool initialized;

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public IThemeManager Manager { get; }

    /// <inheritdoc />
    public SceneStyleSheet Sheet { get; } = new();

    /// <inheritdoc />
    public SceneTheme Active { get; private set; }

    /// <inheritdoc />
    public ScriptValue Tokens { get; }

    /// <inheritdoc />
    public ScriptValue Chosen => activeValue.Value;

    private IEvaluator Evaluator => program?.Evaluator ?? throw new InvalidOperationException("The theme service is not initialized");

    /// <inheritdoc />
    public void Attach(IScriptProgram program)
    {
        this.program = program;
        program.Globals.Define("Theme", Tokens);
    }

    /// <inheritdoc />
    public void Initialize()
    {
        if (initialized)
        {
            return;
        }

        initialized = true;
        foreach (StyleDefinition definition in (program ?? throw new InvalidOperationException("The theme service is not attached")).StyleModules.SelectMany(module => module.Definitions).OfType<StyleDefinition>())
        {
            if (definition.Syntax.Name is not null)
            {
                continue;
            }

            try
            {
                Sheet.TypeStyles.Add(StyleOf(definition));
            }
            catch (ScriptException exception)
            {
                errors.Report($"style for {definition.Syntax.ForWidget}", exception);
            }
        }
    }

    /// <inheritdoc />
    public void SetTheme(ScriptValue theme)
    {
        SceneTheme scene = Resolve(theme);
        activeValue.Assign(theme);
        Active = scene;
        ui.Post(() =>
        {
            Manager.SetTheme(scene);
            Changed?.Invoke();
        });
    }

    /// <inheritdoc />
    public SceneStyle ResolveStyle(ScriptValue value)
        => value switch
        {
            EntityValue { Definition: StyleDefinition definition } => StyleOf(definition),
            LocalStyleValue local => local.Style,
            _ => throw ScriptException.TypeError($"A Style entry is a style but is {value.TypeName}"),
        };

    /// <inheritdoc />
    public LocalStyleValue BuildLocalStyle(StyleSyntax syntax, IScriptScope scope, Action<IDisposable> own)
    {
        StyleBlueprint blueprint = composer.Compose(syntax, scope);
        return new LocalStyleValue(Build(syntax.Name ?? string.Empty, blueprint, own), blueprint);
    }

    /// <summary>
    /// Reads a token of the active theme as a script value, for the <c>Theme</c> global.
    /// </summary>
    /// <param name="theme">The theme value held by the reactive cell.</param>
    /// <param name="token">The token name.</param>
    /// <returns>The value.</returns>
    public ScriptValue Token(ScriptValue theme, string token)
    {
        SceneTheme scene = Resolve(theme);
        object? value = scene.Token(token);
        if (value is not null)
        {
            return converter.FromScene(value);
        }

        return IsCustomToken(token) ? NullValue.Instance : throw ScriptException.TypeError($"The theme {scene.Name} has no token '{token}'.{scene.TokenNames.DidYouMean(token)}");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (IDisposable resource in owned)
        {
            resource.Dispose();
        }

        owned.Clear();
    }

    private bool IsCustomToken(string token)
        => program?.Definitions.OfType<ThemeDefinition>().Any(definition => definition.Syntax.Properties.Any(property => property.Name == token)) == true;

    private SceneTheme Resolve(ScriptValue theme)
    {
        switch (theme)
        {
            case ThemeValue builtin:
                return themes.Find(builtin.Name) ?? throw ScriptException.ValueError($"There is no built-in theme '{builtin.Name}'");
            case EntityValue { Definition: ThemeDefinition definition }:
                return ThemeOf(definition);
            default:
                throw ScriptException.TypeError($"SetTheme needs a theme but got {theme.TypeName}");
        }
    }

    private SceneStyle StyleOf(StyleDefinition definition)
    {
        if (!styles.TryGetValue(definition, out SceneStyle? style))
        {
            style = Build(definition.Syntax.Name ?? string.Empty, composer.Compose(definition.Syntax, definition.Scope), owned.Add);
            styles[definition] = style;
        }

        return style;
    }

    private SceneTheme ThemeOf(ThemeDefinition definition)
    {
        if (themeCache.TryGetValue(definition, out SceneTheme? cached))
        {
            return cached;
        }

        if (!resolving.Add(definition))
        {
            throw ScriptException.CycleError($"The theme {definition.Name} extends itself through the themes it extends", ListValue.Of([new TextValue(definition.Name)]));
        }

        SceneTheme parent;
        try
        {
            parent = BaseOf(definition);
        }
        finally
        {
            resolving.Remove(definition);
        }

        Dictionary<string, object> tokens = [];
        List<string> fonts = [];
        IEvaluator evaluator = Evaluator;
        foreach (PropertyItemSyntax property in definition.Syntax.Properties)
        {
            ScriptValue value = evaluator.EvaluateSynchronously(property.Value, definition.Scope, null, $"theme {definition.Name}.{property.Name}");
            if (property.Name == "Fonts" && value is ListValue list)
            {
                fonts.AddRange(list.Items.OfType<TextValue>().Select(path => ExpandPath(path.Text)));
            }
            else if (converter.ToScene(value) is object converted)
            {
                tokens[property.Name] = converted;
            }
        }

        List<SceneStyle> typeStyles = [.. definition.Syntax.Styles.Select(style => Build(style.Name ?? string.Empty, composer.Compose(style, definition.Scope), owned.Add))];
        SceneTheme theme = parent.Extend(definition.Name, tokens, typeStyles, fonts);
        themeCache[definition] = theme;
        return theme;
    }

    private string ExpandPath(string path)
        => path.StartsWith("~/", StringComparison.Ordinal) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), path[2..]) : path;

    private SceneStyle Build(string styleName, StyleBlueprint blueprint, Action<IDisposable> own)
    {
        SceneStyle style = new(styleName, blueprint.Target);
        foreach (IGrouping<(SceneState? State, string? Part), StyleRule> block in blueprint.Rules.GroupBy(rule => (rule.State, rule.Part)))
        {
            (SceneState? state, string? part) = block.Key;
            SceneProperties target = part is null
                ? state is null ? style.Properties : style.State(state.Value)
                : state is null ? style.Part(part).Properties : style.Part(part).State(state.Value);
            BuildBlock(target, [.. block], own);
        }

        return style;
    }

    private void BuildBlock(SceneProperties target, IReadOnlyList<StyleRule> rules, Action<IDisposable> own)
    {
        ScriptValue[] values = new ScriptValue[rules.Count];
        for (int index = 0; index < rules.Count; index++)
        {
            StyleRule rule = rules[index];
            int position = index;
            ScriptType? expected = catalog.StyleType(rule.Property.Name);
            string name = $"style {rule.Owner}.{rule.Property.Name}";
            if (classifier.IsConstant(rule.Property.Value))
            {
                values[position] = Evaluator.EvaluateSynchronously(rule.Property.Value, rule.Scope, expected, name);
                continue;
            }

            IBinding binding = graph.CreateBinding(
                name,
                () => Evaluator.EvaluateSynchronously(rule.Property.Value, rule.Scope, expected, name),
                value => ui.Post(() =>
                {
                    values[position] = value;
                    try
                    {
                        Apply(target, rules, values);
                    }
                    catch (ScriptException exception)
                    {
                        errors.Report(name, exception);
                    }

                    Changed?.Invoke();
                }),
                error => errors.Report(name, error));
            own(binding);
            values[position] = binding.Value;
        }

        Apply(target, rules, values);
    }

    /// <summary>
    /// Writes a whole block again in rule order, so a later property keeps overriding an earlier one that sets the same values (<c>Padding</c> and <c>PaddingTop</c>) when the earlier one changes. A null value leaves what is beneath.
    /// </summary>
    private void Apply(SceneProperties target, IReadOnlyList<StyleRule> rules, ScriptValue[] values)
    {
        target.Clear();
        for (int index = 0; index < rules.Count; index++)
        {
            if (values[index] is not (null or NullValue))
            {
                Store(target, rules[index].Property.Name, values[index]);
            }
        }
    }

    private SceneTheme BaseOf(ThemeDefinition definition)
    {
        if (definition.Syntax.Extends is not { } name)
        {
            return themes.Dark;
        }

        return definition.Scope.FindQualified(name) switch
        {
            EntityValue { Definition: ThemeDefinition other } => ThemeOf(other),
            ThemeValue builtin => themes.Find(builtin.Name) ?? throw ScriptException.ValueError($"There is no built-in theme '{builtin.Name}'"),
            _ => themes.Find(name) ?? throw ScriptException.ReferenceError($"The theme {definition.Name} extends '{name}', which is not a theme"),
        };
    }

    private void Store(SceneProperties properties, string name, ScriptValue value)
    {
        try
        {
            properties.Set(name, converter.ToScene(value));
        }
        catch (ArgumentException exception)
        {
            throw ScriptException.ValueError($"{name}: {exception.Message}");
        }
    }
}
