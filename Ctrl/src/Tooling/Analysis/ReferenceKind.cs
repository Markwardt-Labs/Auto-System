namespace Markwardt.ControlScript;

/// <summary>
/// How a name is used at a reference.
/// </summary>
internal enum ReferenceKind
{
    /// <summary>The name is declared here.</summary>
    Declaration,

    /// <summary>The value is read.</summary>
    Read,

    /// <summary>The value is assigned.</summary>
    Write,

    /// <summary>The value is called.</summary>
    Call,

    /// <summary>The name is imported here.</summary>
    Import,
}
