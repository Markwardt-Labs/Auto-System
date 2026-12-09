namespace Markwardt.ControlScript;

/// <summary>
/// A group of built-in functions that registers itself into a registry.
/// </summary>
internal interface IBuiltinLibrary
{
    /// <summary>
    /// Registers every function, property, enumeration and record of the library.
    /// </summary>
    /// <param name="registry">The registry to fill.</param>
    void Register(IBuiltinRegistry registry);
}
