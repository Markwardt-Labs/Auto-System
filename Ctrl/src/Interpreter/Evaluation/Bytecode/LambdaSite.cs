namespace Markwardt.ControlScript;

/// <summary>
/// A place in compiled code that makes a lambda. When the lambda is made where a callback type is expected, its body can resolve enumeration shorthands against what the callback returns.
/// </summary>
/// <param name="Lambda">The lambda.</param>
/// <param name="Expected">Where the expected type comes from, or <see langword="null" /> when nothing is expected.</param>
internal sealed record LambdaSite(LambdaExpressionSyntax Lambda, Expectation? Expected = null)
{
    private ParameterLayout? layout;

    /// <summary>
    /// Gets the parameter layout every lambda made here shares.
    /// </summary>
    public ParameterLayout Layout => layout ??= new(Lambda.Parameters);
}
