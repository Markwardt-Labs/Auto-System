namespace Markwardt.ControlScript;

/// <summary>
/// What the reactive cells need from their graph: ambient tracking, change counting, batching and cycle detection.
/// </summary>
internal interface IReactiveContext
{
    /// <summary>
    /// Gets a counter that increases whenever any state changes, which lets unobserved derived values skip validation when nothing changed.
    /// </summary>
    long Version { get; }

    /// <summary>
    /// Gets the tracker that maps containers to the states that hold them.
    /// </summary>
    IContainerTracker Containers { get; }

    /// <summary>
    /// Records a read in the ambient tracking frame, if one is recording.
    /// </summary>
    /// <param name="source">The source that was read, already up to date.</param>
    void RecordRead(IReactiveSource source);

    /// <summary>
    /// Counts a state change.
    /// </summary>
    void NoteChange();

    /// <summary>
    /// Checks whether a state may change now.
    /// </summary>
    /// <param name="source">The state about to change or that just changed.</param>
    /// <returns>A <c>ValueError</c> inside a binding or derive, a <c>CycleError</c> inside an effect that has read the state, otherwise <see langword="null" />.</returns>
    ScriptException? Validate(IReactiveSource source);

    /// <summary>
    /// Creates a <c>CycleError</c> naming the nodes of a cycle.
    /// </summary>
    /// <param name="names">The names in order; the first is repeated at the end for a closed loop.</param>
    /// <returns>The exception.</returns>
    ScriptException CycleError(IReadOnlyList<string> names);

    /// <summary>
    /// Marks a derived value as being computed, so reading it again before it finishes is reported as a cycle.
    /// </summary>
    /// <param name="source">The derived value.</param>
    /// <returns>A handle that ends the computation.</returns>
    /// <exception cref="ScriptException"><c>CycleError</c> when the value is already being computed.</exception>
    IDisposable BeginCompute(IReactiveSource source);

    /// <summary>
    /// Makes a frame the ambient tracking frame until the result is disposed.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <returns>A handle that restores the previous frame.</returns>
    IDisposable Enter(TrackingFrame frame);

    /// <summary>
    /// Takes the next creation order number.
    /// </summary>
    /// <returns>The number.</returns>
    long NextOrder();

    /// <summary>
    /// Queues work for the end of the current batch.
    /// </summary>
    /// <param name="work">The work.</param>
    void Schedule(IScheduledWork work);

    /// <summary>
    /// Removes queued work.
    /// </summary>
    /// <param name="work">The work.</param>
    void Unschedule(IScheduledWork work);
}
