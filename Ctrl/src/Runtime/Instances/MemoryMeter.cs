namespace Markwardt.ControlScript;

/// <summary>
/// Measures the memory an instance holds, for its <c>MaximumMemory</c> limit.
/// </summary>
internal interface IMemoryMeter
{
    /// <summary>
    /// Measures an instance.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="collect">Whether to collect garbage first, so that only live memory counts; a cheap estimate that includes uncollected garbage is made otherwise.</param>
    /// <returns>The bytes it holds.</returns>
    long Measure(IInstance instance, bool collect = false);
}

/// <summary>
/// The default meter. All instances live in one process, so it reports the managed heap of the process, which bounds what any one instance holds.
/// </summary>
internal sealed class MemoryMeter : IMemoryMeter
{
    /// <inheritdoc />
    public long Measure(IInstance instance, bool collect = false)
        => GC.GetTotalMemory(collect);
}
