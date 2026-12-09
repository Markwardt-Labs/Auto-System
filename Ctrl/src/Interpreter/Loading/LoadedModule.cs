namespace Markwardt.ControlScript;

/// <summary>
/// A module that has been read, hashed and parsed but not yet hoisted, with the modules it imports.
/// </summary>
/// <param name="snapshot">The snapshot the module was parsed from.</param>
/// <param name="syntax">The syntax tree.</param>
internal sealed class LoadedModule(ModuleSnapshot snapshot, ModuleSyntax syntax)
{
    /// <summary>
    /// Gets the snapshot the module was parsed from.
    /// </summary>
    public ModuleSnapshot Snapshot { get; } = snapshot;

    /// <summary>
    /// Gets the syntax tree.
    /// </summary>
    public ModuleSyntax Syntax { get; } = syntax;

    /// <summary>
    /// Gets the import statements with the modules they resolved to.
    /// </summary>
    public List<(ImportSyntax Syntax, LoadedModule Module)> Imports { get; } = [];
}
