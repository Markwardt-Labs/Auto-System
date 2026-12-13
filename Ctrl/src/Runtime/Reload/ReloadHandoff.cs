namespace Markwardt.ControlScript;

/// <summary>
/// Carries state cells from the running version of a program to the declarations of a reloaded one, by name and enclosing entity: a top-level state by its module and name, a window state by the window and name, and a component state by the window, the structural position and keys of the component instance, the component and the name. A state declared <c>formerly</c> takes the cell of its old name.
/// </summary>
internal interface IReloadHandoff : IStateHandoff
{
    /// <summary>
    /// Gets or sets the name of the window being rebuilt, whose states are offered the old window's cells.
    /// </summary>
    string? CurrentWindow { get; set; }

    /// <summary>
    /// Gets the states that kept their cells.
    /// </summary>
    IReadOnlyList<string> Kept { get; }

    /// <summary>
    /// Gets the states of the new version that started from their initializer.
    /// </summary>
    IReadOnlyList<string> New { get; }

    /// <summary>
    /// Gets the states of the old version the new version did not take.
    /// </summary>
    IReadOnlyList<string> Dropped { get; }

    /// <summary>
    /// Gets the states that were reset, with the reason.
    /// </summary>
    IReadOnlyList<ReloadReset> Resets { get; }

    /// <summary>
    /// Gets the warnings about dropped or reset states that held data.
    /// </summary>
    IReadOnlyList<string> Warnings { get; }

    /// <summary>
    /// Notes what has to be known of the running program before the new one is loaded.
    /// </summary>
    /// <param name="previous">The running program.</param>
    void Remember(IScriptProgram previous);

    /// <summary>
    /// Points the names of the running program's files at the declarations and states of the new one, so that tasks still running its code call the new functions and see the new states.
    /// </summary>
    /// <param name="previous">The program that was running.</param>
    /// <param name="next">The new program, initialized.</param>
    void Supersede(IScriptProgram previous, IScriptProgram next);

    /// <summary>
    /// Records the cells of the running version and the scopes of the new one.
    /// </summary>
    /// <param name="previous">The running program.</param>
    /// <param name="windows">The open windows of the running program.</param>
    /// <param name="next">The new program.</param>
    void Prepare(IScriptProgram previous, IReadOnlyList<IWindowInstance> windows, IScriptProgram next);

    /// <summary>
    /// Ends the handoff: later declarations start from their initializers.
    /// </summary>
    void Complete();

    /// <summary>
    /// Works out which states were dropped, once the new version has run its declarations.
    /// </summary>
    void Finish();
}

/// <inheritdoc />
internal sealed class ReloadHandoff : IReloadHandoff
{
    private readonly Dictionary<string, IStateCell> cells = new(StringComparer.Ordinal);
    private readonly Dictionary<IScriptScope, string> owners = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<string> taken = new(StringComparer.Ordinal);
    private readonly HashSet<string> resetKeys = new(StringComparer.Ordinal);
    private readonly List<string> kept = [];
    private readonly List<string> added = [];
    private readonly List<string> dropped = [];
    private readonly List<ReloadReset> reset = [];
    private readonly List<string> warnings = [];
    private readonly AsyncLocal<string?> window = new();
    private readonly ReloadTypes types = new();
    private bool completed;

    /// <inheritdoc />
    public string? CurrentWindow
    {
        get => window.Value;
        set => window.Value = value;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Kept => kept;

    /// <inheritdoc />
    public IReadOnlyList<string> New => added;

    /// <inheritdoc />
    public IReadOnlyList<string> Dropped => dropped;

    /// <inheritdoc />
    public IReadOnlyList<ReloadReset> Resets => reset;

    /// <inheritdoc />
    public IReadOnlyList<string> Warnings => warnings;

    /// <inheritdoc />
    public void Remember(IScriptProgram previous)
        => types.Remember(previous);

    /// <inheritdoc />
    public EnumerationType Keep(string modulePath, EnumerationType declared)
        => types.Keep(modulePath, declared);

    /// <inheritdoc />
    public ScriptValue Upgrade(ScriptValue value)
        => types.Upgrade(value);

    /// <inheritdoc />
    public void Supersede(IScriptProgram previous, IScriptProgram next)
    {
        foreach (IScriptModule module in previous.Modules)
        {
            if (module.Scope is not ScriptScope scope || next.Modules.FirstOrDefault(candidate => candidate.Snapshot.Path == module.Snapshot.Path) is not { } newer)
            {
                continue;
            }

            foreach (Variable variable in scope.Variables)
            {
                // A let is the data of the code that uses it, and an import leads to a variable of another file that is moved itself.
                if (variable.Kind is VariableKind.Definition or VariableKind.State or VariableKind.Derive or VariableKind.Constant && newer.Scope.FindLocal(variable.Name) is { } replacement && replacement.Kind == variable.Kind)
                {
                    variable.Supersede(replacement);
                }
            }
        }
    }

    /// <inheritdoc />
    public void Prepare(IScriptProgram previous, IReadOnlyList<IWindowInstance> windows, IScriptProgram next)
    {
        foreach (StateDefinition state in previous.Definitions.OfType<StateDefinition>())
        {
            if (state.Variable.State is IStateCell cell)
            {
                cells[$"{state.ModulePath}::{state.Name}"] = cell;
            }
        }

        foreach (IWindowInstance open in windows)
        {
            Collect($"window {open.Definition.Name}", open.Scope);
            foreach (IScriptScope component in open.ComponentScopes)
            {
                Collect($"component {open.Definition.Name}{component.Identity}", component);
            }
        }

        foreach (IScriptModule module in next.Modules)
        {
            owners[module.Scope] = module.Snapshot.Path;
        }

        types.Match(previous, next);
    }

    /// <inheritdoc />
    public IStateCell? Take(StateDeclarationSyntax declaration, IScriptScope scope)
    {
        if (completed)
        {
            return null;
        }

        string? prefix = Owner(scope);
        if (prefix is null)
        {
            return null;
        }

        foreach (string name in new[] { declaration.Name, declaration.FormerName }.OfType<string>())
        {
            string key = $"{prefix}::{name}";
            if (cells.TryGetValue(key, out IStateCell? cell) && taken.Add(key))
            {
                kept.Add(Label(prefix, declaration.Name));
                return cell;
            }
        }

        added.Add(Label(prefix, declaration.Name));
        return null;
    }

    /// <inheritdoc />
    public void Reset(StateDeclarationSyntax declaration, IScriptScope scope, string reason)
    {
        string? prefix = Owner(scope);
        string label = Label(prefix ?? string.Empty, declaration.Name);
        kept.Remove(label);
        reset.Add(new ReloadReset { Name = label, Reason = reason });
        resetKeys.Add($"{prefix}::{declaration.Name}");
        IStateCell? old = prefix is null ? null : cells.GetValueOrDefault($"{prefix}::{declaration.Name}");
        if (old is not null && Holds(old.Value))
        {
            warnings.Add($"The state '{label}' was reset and held data: {reason}");
        }
    }

    /// <inheritdoc />
    public void Complete()
        => completed = true;

    /// <inheritdoc />
    public void Finish()
    {
        foreach (KeyValuePair<string, IStateCell> cell in cells)
        {
            if (taken.Contains(cell.Key) || resetKeys.Contains(cell.Key))
            {
                continue;
            }

            int split = cell.Key.LastIndexOf("::", StringComparison.Ordinal);
            string label = Label(cell.Key[..split], cell.Key[(split + 2)..]);
            dropped.Add(label);
            if (Holds(cell.Value.Value))
            {
                warnings.Add($"The state '{label}' was dropped while holding data: {cell.Value.Value.Describe()}. Rename with 'formerly' to keep it");
            }
        }
    }

    private void Collect(string prefix, IScriptScope declaring)
    {
        if (declaring is not ScriptScope scope)
        {
            return;
        }

        foreach (Variable variable in scope.Variables)
        {
            if (variable is { Kind: VariableKind.State, State: IStateCell cell })
            {
                cells.TryAdd($"{prefix}::{variable.Name}", cell);
            }
        }
    }

    private string? Owner(IScriptScope scope)
    {
        if (owners.TryGetValue(scope, out string? module))
        {
            return module;
        }

        if (window.Value is not string name)
        {
            return null;
        }

        return scope.Identity is { } component
            ? $"component {name}{component}"
            : scope.Parent is not null && owners.ContainsKey(scope.Parent) ? $"window {name}" : null;
    }

    private string Label(string prefix, string name)
    {
        if (prefix.StartsWith("window ", StringComparison.Ordinal))
        {
            return $"{prefix["window ".Length..]}.{name}";
        }

        return prefix.StartsWith("component ", StringComparison.Ordinal)
            ? $"{prefix["component ".Length..prefix.IndexOf('/', StringComparison.Ordinal)]}.{prefix[(prefix.LastIndexOf('#') + 1)..]}.{name}"
            : name;
    }

    private bool Holds(ScriptValue value)
        => value switch
        {
            NullValue => false,
            ConditionValue boolean => boolean.Value,
            IntegerValue integer => integer.Value != 0,
            TextValue text => text.Text.Length > 0,
            ListValue list => list.Count > 0,
            MapValue map => map.Entries.Count > 0,
            _ => true,
        };
}
