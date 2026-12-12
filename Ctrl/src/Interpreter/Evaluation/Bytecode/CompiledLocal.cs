namespace Markwardt.ControlScript;

/// <summary>
/// A name declared in a function being compiled: a register, or a cell when closures or the interpreter see it.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Slot">The register or cell.</param>
/// <param name="IsCell">Whether it is a cell.</param>
/// <param name="Kind">What it is declared as.</param>
/// <param name="Type">Its annotation.</param>
/// <param name="IsPrivate">Whether it is private to its module.</param>
internal sealed record CompiledLocal(string Name, int Slot, bool IsCell, VariableKind Kind, TypeSyntax? Type, bool IsPrivate = false);
