namespace Markwardt.ControlScript;

/// <summary>
/// A lexical scope: a set of names with a parent scope.
/// </summary>
internal interface IScriptScope
{
    /// <summary>
    /// Gets the enclosing scope, or <see langword="null" /> for the root.
    /// </summary>
    IScriptScope? Parent { get; }

    /// <summary>
    /// Gets or sets what tells the body scope of a component instance from others across hot reloads (its structural position, keys and component), or <see langword="null" /> for any other scope.
    /// </summary>
    string? Identity { get; set; }

    /// <summary>
    /// Gets every name visible from this scope, for suggestions.
    /// </summary>
    IEnumerable<string> VisibleNames { get; }

    /// <summary>
    /// Gets a number that only grows, and does so whenever a name is declared in this scope or given another variable, so that a name found before is known to still mean the same.
    /// </summary>
    int Version { get; }

    /// <summary>
    /// Finds a name declared in this scope only.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The variable, or <see langword="null" />.</returns>
    Variable? FindLocal(string name);

    /// <summary>
    /// Finds a name in this scope or an enclosing one.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The variable, or <see langword="null" />.</returns>
    Variable? Find(string name);

    /// <summary>
    /// Adds a variable to this scope.
    /// </summary>
    /// <param name="variable">The variable.</param>
    /// <returns>The same variable.</returns>
    /// <exception cref="ScriptException">A <c>ReferenceError</c> when the name is already declared in this scope.</exception>
    Variable Add(Variable variable);

    /// <summary>
    /// Declares a name with a value in this scope.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    /// <param name="kind">What the name is declared as.</param>
    /// <param name="type">The annotation checked on assignment.</param>
    /// <returns>The new variable.</returns>
    /// <exception cref="ScriptException">A <c>ReferenceError</c> when the name is already declared in this scope.</exception>
    Variable Declare(string name, ScriptValue value, VariableKind kind = VariableKind.Let, ScriptType? type = null);

    /// <summary>
    /// Creates a nested scope.
    /// </summary>
    /// <returns>The new scope.</returns>
    IScriptScope CreateChild();
}

/// <summary>
/// Looks up names that may be qualified by a module alias.
/// </summary>
internal static class ScriptScopeExtensions
{
    extension(IScriptScope scope)
    {
        /// <summary>
        /// Reads the value of a name such as <c>Card</c> or <c>Kit.Card</c>, where every part before the last is the alias of an imported module.
        /// </summary>
        /// <param name="name">The possibly dotted name.</param>
        /// <returns>The value, or <see langword="null" /> when a part does not exist, is private or is not initialized yet.</returns>
        public ScriptValue? FindQualified(string name)
        {
            string[] segments = name.Split('.');
            Variable? variable = scope.Find(segments[0]);
            if (variable is null || !variable.IsInitialized)
            {
                return null;
            }

            ScriptValue value = variable.Read();
            for (int index = 1; index < segments.Length; index++)
            {
                if (value is not ModuleValue module || module.Module.FindExport(segments[index]) is not Variable export || !export.IsInitialized)
                {
                    return null;
                }

                value = export.Read();
            }

            return value;
        }
    }
}

/// <summary>
/// The default scope: variables in numbered slots, in the order they were declared. A scope holds few names, so they are found by scanning the slots, and only a large one (a module) keeps an index of its names.
/// </summary>
/// <param name="parent">The enclosing scope.</param>
internal sealed class ScriptScope(IScriptScope? parent = null) : IScriptScope
{
    private readonly int indexedFrom = 9;
    private Variable[] slots = [];
    private int count;
    private Dictionary<string, Variable>? index;

    /// <inheritdoc />
    public IScriptScope? Parent { get; } = parent;

    /// <inheritdoc />
    public string? Identity { get; set; }

    /// <inheritdoc />
    public int Version => count;

    /// <inheritdoc />
    public IEnumerable<string> VisibleNames => Variables.Select(variable => variable.Name).Concat(Parent?.VisibleNames ?? []);

    /// <summary>
    /// Gets the variables declared in this scope, by slot.
    /// </summary>
    public IReadOnlyList<Variable> Variables => new ArraySegment<Variable>(slots, 0, count);

    /// <inheritdoc />
    public Variable? FindLocal(string name)
    {
        if (index is not null)
        {
            return index.GetValueOrDefault(name);
        }

        for (int slot = 0; slot < count; slot++)
        {
            if (string.Equals(slots[slot].Name, name, StringComparison.Ordinal))
            {
                return slots[slot];
            }
        }

        return null;
    }

    /// <inheritdoc />
    public Variable? Find(string name)
        => FindLocal(name) ?? Parent?.Find(name);

    /// <inheritdoc />
    public Variable Add(Variable variable)
    {
        if (FindLocal(variable.Name) is not null)
        {
            throw ScriptException.ReferenceError($"'{variable.Name}' is already declared in this scope");
        }

        if (count == slots.Length)
        {
            Array.Resize(ref slots, count == 0 ? 2 : count * 2);
        }

        slots[count++] = variable;
        if (index is not null)
        {
            index.Add(variable.Name, variable);
        }
        else if (count == indexedFrom)
        {
            index = Variables.ToDictionary(declared => declared.Name, StringComparer.Ordinal);
        }

        return variable;
    }

    /// <inheritdoc />
    public Variable Declare(string name, ScriptValue value, VariableKind kind = VariableKind.Let, ScriptType? type = null)
    {
        Variable variable = new(name, kind, type);
        variable.Initialize(value);
        return Add(variable);
    }

    /// <inheritdoc />
    public IScriptScope CreateChild()
        => new ScriptScope(this);
}
