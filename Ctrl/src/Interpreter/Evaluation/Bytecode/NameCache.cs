namespace Markwardt.ControlScript;

/// <summary>
/// Where a name that is not local to a compiled function was last found.
/// </summary>
/// <param name="Scope">The module scope, or the root scope, the search went on from.</param>
/// <param name="Stamp">The versions of that scope and of the root added together, which changes when either declares a name.</param>
/// <param name="Variable">The variable found.</param>
internal sealed record NameCache(IScriptScope Scope, int Stamp, Variable Variable);
