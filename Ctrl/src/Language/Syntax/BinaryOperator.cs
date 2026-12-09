namespace Markwardt.ControlScript;

/// <summary>
/// A binary operator.
/// </summary>
internal enum BinaryOperator
{
    /// <summary>
    /// The `+` operator.
    /// </summary>
    Add,

    /// <summary>
    /// The `-` operator.
    /// </summary>
    Subtract,

    /// <summary>
    /// The `*` operator.
    /// </summary>
    Multiply,

    /// <summary>
    /// The `/` operator.
    /// </summary>
    Divide,

    /// <summary>
    /// The `%` operator.
    /// </summary>
    Remainder,

    /// <summary>
    /// The `**` operator.
    /// </summary>
    Power,

    /// <summary>
    /// The `==` operator.
    /// </summary>
    Equal,

    /// <summary>
    /// The `!=` operator.
    /// </summary>
    NotEqual,

    /// <summary>
    /// The `&lt;` operator.
    /// </summary>
    Less,

    /// <summary>
    /// The `&lt;=` operator.
    /// </summary>
    LessOrEqual,

    /// <summary>
    /// The `&gt;` operator.
    /// </summary>
    Greater,

    /// <summary>
    /// The `&gt;=` operator.
    /// </summary>
    GreaterOrEqual,

    /// <summary>
    /// The `in` membership operator.
    /// </summary>
    In,

    /// <summary>
    /// The `&amp;&amp;` operator.
    /// </summary>
    And,

    /// <summary>
    /// The `||` operator.
    /// </summary>
    Or,

    /// <summary>
    /// The `??` operator.
    /// </summary>
    Coalesce,

    /// <summary>
    /// The `|&gt;` operator.
    /// </summary>
    Pipe,
}
