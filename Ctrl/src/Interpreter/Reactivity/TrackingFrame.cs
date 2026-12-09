namespace Markwardt.ControlScript;

/// <summary>
/// The ambient context of one tracked evaluation: where reads are recorded as dependencies, whether the code must be pure, and which effect run owns <c>OnCleanup</c>.
/// A frame is closed when the synchronous part of its evaluation ends, so code that resumes later reads without recording.
/// </summary>
/// <param name="name">The name of the derive, binding or effect, for diagnostics.</param>
/// <param name="isPure">Whether the code may not assign state, start tasks or suspend.</param>
/// <param name="isRecording">Whether reads are recorded.</param>
/// <param name="owner">The scope that receives <c>OnCleanup</c> registrations, or <see langword="null" />.</param>
internal sealed class TrackingFrame(string? name, bool isPure, bool isRecording, ICleanupScope? owner)
{
    /// <summary>
    /// Gets the name of the evaluation.
    /// </summary>
    public string? Name { get; } = name;

    /// <summary>
    /// Gets whether the code must be pure.
    /// </summary>
    public bool IsPure { get; } = isPure;

    /// <summary>
    /// Gets whether reads are currently recorded.
    /// </summary>
    public bool IsRecording { get; private set; } = isRecording;

    /// <summary>
    /// Gets the scope that receives cleanup registrations.
    /// </summary>
    public ICleanupScope? Owner { get; } = owner;

    /// <summary>
    /// Gets the recorded dependencies with the version each had when it was read.
    /// </summary>
    public Dictionary<IReactiveSource, long> Reads { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Records a read.
    /// </summary>
    /// <param name="source">The source that was read, already up to date.</param>
    public void Record(IReactiveSource source)
    {
        if (IsRecording)
        {
            Reads.TryAdd(source, source.Version);
        }
    }

    /// <summary>
    /// Stops recording; used when the synchronous part of the evaluation is over.
    /// </summary>
    public void Close()
        => IsRecording = false;
}
