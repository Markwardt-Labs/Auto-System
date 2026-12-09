namespace Markwardt.ControlScript;

/// <summary>
/// One loaded module: its snapshot, syntax, top-level scope and the definitions hoisted from it. There is exactly one per path in a program.
/// </summary>
internal interface IScriptModule
{
    /// <summary>
    /// Gets the snapshot the module was parsed from.
    /// </summary>
    ModuleSnapshot Snapshot { get; }

    /// <summary>
    /// Gets the syntax tree.
    /// </summary>
    ModuleSyntax Syntax { get; }

    /// <summary>
    /// Gets the top-level scope: hoisted definitions, imports and top-level variables.
    /// </summary>
    IScriptScope Scope { get; }

    /// <summary>
    /// Gets the modules this one imports, in import order.
    /// </summary>
    IReadOnlyList<IScriptModule> Imports { get; }

    /// <summary>
    /// Gets the modules whose type styles this one requests with <c>import styles from</c>, in the order of those lines.
    /// </summary>
    IReadOnlyList<IScriptModule> StyleRequests { get; }

    /// <summary>
    /// Gets every definition the module declares, in file order.
    /// </summary>
    IReadOnlyList<Definition> Definitions { get; }

    /// <summary>
    /// Gets the names other modules can import: everything declared at top level that is not <c>private</c>.
    /// </summary>
    IReadOnlyList<Variable> Exports { get; }

    /// <summary>
    /// Finds an importable name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The variable, or <see langword="null" /> when the module declares no public name like that.</returns>
    Variable? FindExport(string name);

    /// <summary>
    /// Finds a definition by name and kind.
    /// </summary>
    /// <typeparam name="TDefinition">The kind of definition.</typeparam>
    /// <param name="name">The declared name.</param>
    /// <returns>The definition, or <see langword="null" />.</returns>
    TDefinition? FindDefinition<TDefinition>(string name)
        where TDefinition : Definition;
}

/// <summary>
/// The default module.
/// </summary>
/// <param name="snapshot">The snapshot.</param>
/// <param name="syntax">The syntax tree.</param>
/// <param name="scope">The top-level scope.</param>
/// <param name="imports">The imported modules.</param>
/// <param name="styleRequests">The modules whose styles are requested.</param>
internal sealed class ScriptModule(ModuleSnapshot snapshot, ModuleSyntax syntax, IScriptScope scope, IReadOnlyList<IScriptModule> imports, IReadOnlyList<IScriptModule> styleRequests) : IScriptModule
{
    private readonly List<Definition> definitions = [];
    private readonly List<Variable> exports = [];

    /// <inheritdoc />
    public ModuleSnapshot Snapshot { get; } = snapshot;

    /// <inheritdoc />
    public ModuleSyntax Syntax { get; } = syntax;

    /// <inheritdoc />
    public IScriptScope Scope { get; } = scope;

    /// <inheritdoc />
    public IReadOnlyList<IScriptModule> Imports { get; } = imports;

    /// <inheritdoc />
    public IReadOnlyList<IScriptModule> StyleRequests { get; } = styleRequests;

    /// <inheritdoc />
    public IReadOnlyList<Definition> Definitions => definitions;

    /// <inheritdoc />
    public IReadOnlyList<Variable> Exports => exports;

    /// <summary>
    /// Records a definition.
    /// </summary>
    /// <param name="definition">The definition.</param>
    public void AddDefinition(Definition definition)
        => definitions.Add(definition);

    /// <summary>
    /// Records an importable name.
    /// </summary>
    /// <param name="variable">The variable.</param>
    public void AddExport(Variable variable)
        => exports.Add(variable);

    /// <inheritdoc />
    public Variable? FindExport(string name)
        => exports.Find(variable => variable.Name == name);

    /// <inheritdoc />
    public TDefinition? FindDefinition<TDefinition>(string name)
        where TDefinition : Definition
        => definitions.OfType<TDefinition>().FirstOrDefault(definition => definition.Name == name);
}
