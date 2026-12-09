namespace Markwardt.AutoSystem;

/// <summary>Machine-wide usage plus every process.</summary>
/// <param name="CpuPercent">The total CPU use across all cores as a percentage of the whole machine.</param>
/// <param name="MemoryUsedBytes">The memory in use.</param>
/// <param name="MemoryTotalBytes">The installed memory.</param>
/// <param name="Processes">The processes.</param>
public sealed record SystemUsage(double CpuPercent, long MemoryUsedBytes, long MemoryTotalBytes, IReadOnlyList<ProcessUsage> Processes);
