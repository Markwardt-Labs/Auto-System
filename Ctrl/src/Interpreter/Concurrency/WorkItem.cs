namespace Markwardt.ControlScript;

/// <summary>
/// One unit of work queued on a scheduler; running it is a task slice.
/// </summary>
/// <param name="Callback">The callback to run.</param>
/// <param name="State">The state passed to the callback.</param>
internal readonly record struct WorkItem(SendOrPostCallback Callback, object? State);
