namespace Markwardt.ControlScript;

/// <summary>
/// Where a value is checked against an annotation, which decides how a failure is worded.
/// </summary>
internal enum CoercionKind
{
    /// <summary>A parameter, named in the failure with its function.</summary>
    Parameter,

    /// <summary>The result of a function, named in the failure with the function.</summary>
    Result,

    /// <summary>The annotation of a declared name.</summary>
    Declaration,

    /// <summary>An assignment to an annotated name, where the failure is passed on as it is.</summary>
    Assignment,
}
