namespace Markwardt.ControlScript;

/// <summary>
/// The kind of a canvas draw command.
/// </summary>
internal enum CanvasCommandKind
{
    /// <summary>FillRectangle.</summary>
    FillRectangle,
    /// <summary>StrokeRectangle.</summary>
    StrokeRectangle,
    /// <summary>FillRoundedRectangle.</summary>
    FillRoundedRectangle,
    /// <summary>FillCircle.</summary>
    FillCircle,
    /// <summary>StrokeCircle.</summary>
    StrokeCircle,
    /// <summary>DrawLine.</summary>
    DrawLine,
    /// <summary>DrawPolyline.</summary>
    DrawPolyline,
    /// <summary>FillPolygon.</summary>
    FillPolygon,
    /// <summary>DrawText.</summary>
    DrawText,
    /// <summary>DrawImage.</summary>
    DrawImage,
    /// <summary>Clip.</summary>
    Clip,
    /// <summary>Save.</summary>
    Save,
    /// <summary>Restore.</summary>
    Restore,
    /// <summary>Translate.</summary>
    Translate,
    /// <summary>Scale.</summary>
    Scale,
}
