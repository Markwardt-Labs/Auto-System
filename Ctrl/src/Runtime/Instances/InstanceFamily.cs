namespace Markwardt.ControlScript;

/// <summary>
/// The parent side of the relation between instances: it counts its children, knows how deep it is, and stops the ones that are not detached when it stops.
/// </summary>
internal interface IInstanceFamily
{
    /// <summary>
    /// Gets how many parents are above the instance, zero for an instance started from the command line.
    /// </summary>
    int Depth { get; }

    /// <summary>
    /// Gets how many children the instance started that are still running.
    /// </summary>
    int LiveChildren { get; }

    /// <summary>
    /// Records a child.
    /// </summary>
    /// <param name="child">The child.</param>
    /// <param name="detached">Whether it outlives its parent.</param>
    void AddChild(IInstance child, bool detached);
}
