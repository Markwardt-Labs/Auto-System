namespace Markwardt.ControlScript;

/// <summary>
/// An <c>import</c> statement together with the module it resolved to.
/// </summary>
internal sealed record ModuleImport
{
    /// <summary>
    /// Gets the import statement.
    /// </summary>
    public required ImportSyntax Syntax { get; init; }

    /// <summary>
    /// Gets the imported module.
    /// </summary>
    public required IScriptModule Module { get; init; }
}
