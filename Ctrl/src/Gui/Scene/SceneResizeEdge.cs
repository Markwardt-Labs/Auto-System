namespace Markwardt.ControlScript;

/// <summary>
/// The edge or corner of an undecorated window that a resize drag starts from.
/// </summary>
internal enum SceneResizeEdge
{
    /// <summary>Top edge (n).</summary>
    North,
    /// <summary>Bottom edge (s).</summary>
    South,
    /// <summary>Right edge (e).</summary>
    East,
    /// <summary>Left edge (w).</summary>
    West,
    /// <summary>Top right corner (ne).</summary>
    NorthEast,
    /// <summary>Top left corner (nw).</summary>
    NorthWest,
    /// <summary>Bottom right corner (se).</summary>
    SouthEast,
    /// <summary>Bottom left corner (sw).</summary>
    SouthWest,
}
