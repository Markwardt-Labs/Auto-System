namespace Markwardt.ControlScript;

/// <summary>
/// One line of a flex container: the items that share a main axis run.
/// </summary>
internal sealed class FlexLine
{
    /// <summary>
    /// Gets the items of the line in order.
    /// </summary>
    public List<FlexItem> Items { get; } = [];

    /// <summary>
    /// Gets or sets the cross size of the line.
    /// </summary>
    public double CrossSize { get; set; }

    /// <summary>
    /// Gets or sets the cross position of the line relative to the content box.
    /// </summary>
    public double CrossPosition { get; set; }
}
