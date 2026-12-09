namespace Markwardt.ControlScript;

/// <summary>
/// Creates and caches the system cursors for the language's cursor shapes.
/// </summary>
internal interface ISdlCursors : IDisposable
{
    /// <summary>
    /// Gets the SDL cursor handle of a shape.
    /// </summary>
    /// <param name="shape">The shape.</param>
    /// <returns>The cursor handle, or zero when the system has none.</returns>
    nint Get(SceneCursorShape shape);
}

/// <inheritdoc />
internal sealed class SdlCursors : ISdlCursors
{
    private readonly Dictionary<SceneCursorShape, nint> cursors = [];

    /// <inheritdoc />
    public nint Get(SceneCursorShape shape)
    {
        if (!cursors.TryGetValue(shape, out nint cursor))
        {
            cursor = SDL3.SDL.CreateSystemCursor(shape switch
            {
                SceneCursorShape.Pointer => SDL3.SDL.SystemCursor.Pointer,
                SceneCursorShape.Text => SDL3.SDL.SystemCursor.Text,
                SceneCursorShape.Move => SDL3.SDL.SystemCursor.Move,
                SceneCursorShape.NotAllowed => SDL3.SDL.SystemCursor.NotAllowed,
                SceneCursorShape.Grab => SDL3.SDL.SystemCursor.Grab,
                SceneCursorShape.Crosshair => SDL3.SDL.SystemCursor.Crosshair,
                SceneCursorShape.ResizeHorizontal => SDL3.SDL.SystemCursor.EWResize,
                SceneCursorShape.ResizeVertical => SDL3.SDL.SystemCursor.NSResize,
                SceneCursorShape.Wait => SDL3.SDL.SystemCursor.Wait,
                _ => SDL3.SDL.SystemCursor.Default,
            });
            cursors[shape] = cursor;
        }

        return cursor;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (nint cursor in cursors.Values.Where(cursor => cursor != 0))
        {
            SDL3.SDL.DestroyCursor(cursor);
        }

        cursors.Clear();
    }
}
