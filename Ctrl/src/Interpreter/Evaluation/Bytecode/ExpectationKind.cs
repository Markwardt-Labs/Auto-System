namespace Markwardt.ControlScript;

/// <summary>
/// Where the type an expression is expected to have comes from, which is what an enumeration shorthand such as <c>.Left</c> is resolved against.
/// </summary>
internal enum ExpectationKind
{
    /// <summary>An annotation.</summary>
    Type,

    /// <summary>The result type of the running function, or the type a callback is expected to return.</summary>
    Result,

    /// <summary>The element type of the list that is expected.</summary>
    Element,

    /// <summary>The enumeration of the member in a register.</summary>
    Like,

    /// <summary>The parameter a call gives the argument to.</summary>
    Argument,

    /// <summary>The annotation of the variable in a cell.</summary>
    Variable,

    /// <summary>The type of a field of the record in a register.</summary>
    Field,
}
