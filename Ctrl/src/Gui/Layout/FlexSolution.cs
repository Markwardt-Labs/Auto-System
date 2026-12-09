namespace Markwardt.ControlScript;

/// <summary>
/// The solved lines of a flex container and the extents of its content.
/// </summary>
/// <param name="Lines">The lines in cross order.</param>
/// <param name="MainSize">The main axis extent of the content (the container size when definite, else the longest line).</param>
/// <param name="CrossSize">The cross axis extent of the content (the sum of the natural line sizes and gaps).</param>
internal sealed record FlexSolution(IReadOnlyList<FlexLine> Lines, double MainSize, double CrossSize);
