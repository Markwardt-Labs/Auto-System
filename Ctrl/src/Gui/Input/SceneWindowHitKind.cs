namespace Markwardt.ControlScript;

/// <summary>
/// What a point of an undecorated window means to the window itself.
/// </summary>
internal enum SceneWindowHitKind
{
    /// <summary>Outside the window.</summary>
    None,
    /// <summary>Ordinary content that handles the pointer itself.</summary>
    Client,
    /// <summary>A drag region that moves the window.</summary>
    Drag,
    /// <summary>A window button of a title bar.</summary>
    Button,
    /// <summary>The resize border.</summary>
    Resize,
}
