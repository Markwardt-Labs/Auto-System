namespace Markwardt.AutoSystem.Tests;

public sealed class ProcessMonitorTests
{
    private static void WriteProc(TempFolder folder, long cpuTotal, long cpuIdle, long processTicks)
    {
        File.WriteAllText(folder.File("stat"), $"cpu  {cpuTotal - cpuIdle} 0 0 {cpuIdle} 0 0 0 0 0 0\ncpu0 1 1 1 1\n");
        File.WriteAllText(folder.File("meminfo"), "MemTotal:       8000000 kB\nMemFree:        1000000 kB\nMemAvailable:   3000000 kB\n");
        Directory.CreateDirectory(folder.File("123"));
        File.WriteAllText(folder.File("123/stat"), $"123 (my proc) S 1 1 1 0 -1 0 0 0 0 0 {processTicks} 0 0 0 20 0 1 0 100 1000 250 0\n");
        Directory.CreateDirectory(folder.File("self"));
    }

    [Fact]
    public void ReadsMemoryAndProcesses()
    {
        using TempFolder folder = new();
        WriteProc(folder, 1000, 800, 0);
        SystemUsage usage = new ProcessMonitor(folder.Path, 100, 4096).Sample();
        Assert.Equal(8000000L * 1024, usage.MemoryTotalBytes);
        Assert.Equal(5000000L * 1024, usage.MemoryUsedBytes);
        ProcessUsage process = Assert.Single(usage.Processes);
        Assert.Equal(123, process.Pid);
        Assert.Equal("my proc", process.Name);
        Assert.Equal(250L * 4096, process.MemoryBytes);
    }

    [Fact]
    public void ComputesCpuFromTheDifferenceBetweenSamples()
    {
        using TempFolder folder = new();
        WriteProc(folder, 1000, 800, 0);
        ProcessMonitor monitor = new(folder.Path, 100, 4096);
        monitor.Sample();
        Thread.Sleep(200);
        WriteProc(folder, 2000, 1500, 50);
        SystemUsage usage = monitor.Sample();
        Assert.InRange(usage.CpuPercent, 29, 31);
        Assert.True(usage.Processes[0].CpuPercent > 0);
    }
}
