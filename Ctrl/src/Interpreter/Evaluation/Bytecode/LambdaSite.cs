namespace Markwardt.ControlScript;

/// <summary>
/// A lambda that is made where a callback type is expected, so that its body can resolve enumeration shorthands against what the callback returns.
/// </summary>
/// <param name="Lambda">The lambda.</param>
/// <param name="Expected">Where the expected type comes from.</param>
internal sealed record LambdaSite(LambdaExpressionSyntax Lambda, Expectation Expected);
