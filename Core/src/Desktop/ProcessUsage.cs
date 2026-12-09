namespace Markwardt.AutoSystem;

/// <summary>One process in a sample.</summary>
/// <param name="Pid">The process id.</param>
/// <param name="Name">The command name.</param>
/// <param name="CpuPercent">The CPU use since the previous sample, where 100 is one full core.</param>
/// <param name="MemoryBytes">The resident memory.</param>
public sealed record ProcessUsage(int Pid, string Name, double CpuPercent, long MemoryBytes);
