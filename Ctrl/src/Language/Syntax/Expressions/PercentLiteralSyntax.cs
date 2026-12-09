namespace Markwardt.ControlScript;

/// <summary>
/// A percent literal such as `50%`.
/// </summary>
internal sealed record PercentLiteralSyntax : LiteralSyntax
{
    /// <summary>
    /// The number before the percent sign, 50 for `50%`.
    /// </summary>
    public required decimal Value { get; init; }
}
