namespace Markwardt.AutoSystem;

/// <summary>A new thumbnail of a window was written.</summary>
/// <param name="WindowId">The identifier of the window.</param>
/// <param name="Seq">The sequence number of the thumbnail.</param>
/// <param name="Path">The file the thumbnail was written to.</param>
public sealed record ThumbnailEvent(int WindowId, long Seq, string Path) : CompositorEvent;
