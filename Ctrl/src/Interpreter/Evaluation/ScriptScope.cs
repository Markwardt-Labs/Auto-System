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
/// The default scope: a dictionary of variables.
/// </summary>
/// <param name="parent">The enclosing scope.</param>
internal sealed class ScriptScope(IScriptScope? parent = null) : IScriptScope
{
    private readonly Dictionary<string, Variable> variables = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public IScriptScope? Parent { get; } = parent;

    /// <inheritdoc />
    public string? Identity { get; set; }

    /// <inheritdoc />
    public IEnumerable<string> VisibleNames => variables.Keys.Concat(Parent?.VisibleNames ?? []);

    /// <summary>
    /// Gets the variables declared in this scope.
    /// </summary>
    public IReadOnlyDictionary<string, Variable> Variables => variables;

    /// <inheritdoc />
    public Variable? FindLocal(string name)
        => variables.GetValueOrDefault(name);

    /// <inheritdoc />
    public Variable? Find(string name)
        => variables.GetValueOrDefault(name) ?? Parent?.Find(name);

    /// <inheritdoc />
    public Variable Add(Variable variable)
    {
        if (!variables.TryAdd(variable.Name, variable))
        {
            throw ScriptException.ReferenceError($"'{variable.Name}' is already declared in this scope");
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
