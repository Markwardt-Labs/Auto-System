namespace Markwardt.ControlScript;

/// <summary>
/// An assignment operator.
/// </summary>
internal enum AssignmentOperator
{
    /// <summary>
    /// The `=` operator.
    /// </summary>
    Assign,

    /// <summary>
    /// The `+=` operator.
    /// </summary>
    AddAssign,

    /// <summary>
    /// The `-=` operator.
    /// </summary>
    SubtractAssign,

    /// <summary>
    /// The `*=` operator.
    /// </summary>
    MultiplyAssign,

    /// <summary>
    /// The `/=` operator.
    /// </summary>
    DivideAssign,

    /// <summary>
    /// The `%=` operator.
    /// </summary>
    RemainderAssign,

    /// <summary>
    /// The `**=` operator.
    /// </summary>
    PowerAssign,

    /// <summary>
    /// The `??=` operator.
    /// </summary>
    CoalesceAssign,
}
