namespace Markwardt.ControlScript;

/// <summary>
/// A use of a name that is not local to the compiled function.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Locals">The local names visible there, which are suggested when the name is unknown.</param>
/// <param name="IsImplicit">Whether it is <c>_</c>.</param>
internal sealed record NameSite(string Name, IReadOnlyList<string> Locals, bool IsImplicit);
