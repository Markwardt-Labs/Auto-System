namespace Markwardt.ControlScript;

/// <summary>
/// What a name in a scope was declared as.
/// </summary>
internal enum VariableKind
{
    /// <summary>
    /// A mutable <c>let</c> binding, a parameter or a loop variable.
    /// </summary>
    Let,

    /// <summary>
    /// An immutable <c>constant</c> binding.
    /// </summary>
    Constant,

    /// <summary>
    /// A reactive <c>state</c>.
    /// </summary>
    State,

    /// <summary>
    /// A <c>derive</c> value.
    /// </summary>
    Derive,

    /// <summary>
    /// A function, entity, record or enumeration.
    /// </summary>
    Definition,

    /// <summary>
    /// A name brought in by an import.
    /// </summary>
    Import,
}
