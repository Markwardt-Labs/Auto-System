namespace Markwardt.ControlScript;

/// <summary>
/// The rows of a virtualized list or table that exist as nodes: a first position and a count.
/// </summary>
/// <param name="First">The position of the first realized row.</param>
/// <param name="Count">The number of realized rows.</param>
internal sealed record RealizedRange(int First, int Count);
