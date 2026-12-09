namespace Markwardt.AutoSystem.Tests;

/// <summary>Collects what the compositor test client prints about the input it receives.</summary>
public sealed class CompositorClientOutput
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> lines = new();

    /// <summary>Starts reading the output of a test client.</summary>
    /// <param name="process">The test client process.</param>
    public CompositorClientOutput(System.Diagnostics.Process process)
        => Task.Run(async () =>
        {
            while (await process.StandardOutput.ReadLineAsync() is string line)
            {
                lines.Enqueue(line);
            }
        });

    /// <summary>Gets every line printed so far.</summary>
    public IReadOnlyList<string> Lines => [.. lines];

    /// <summary>Waits until a line has been printed.</summary>
    /// <param name="line">The exact line.</param>
    /// <param name="milliseconds">How long to wait.</param>
    public async Task WaitFor(string line, int milliseconds = 5000)
    {
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (!lines.Contains(line))
        {
            Assert.True(DateTime.UtcNow < deadline, $"Missing '{line}'. Got: {string.Join(" | ", lines)}");
            await Task.Delay(20);
        }
    }

    /// <summary>Waits until the number of key and axis lines reaches a count and returns them.</summary>
    /// <param name="count">How many input lines to wait for.</param>
    /// <param name="milliseconds">How long to wait.</param>
    public async Task<IReadOnlyList<string>> Input(int count, int milliseconds = 5000)
    {
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (true)
        {
            List<string> input = [.. lines.Where(l => l.StartsWith("KEY ", StringComparison.Ordinal) || l.StartsWith("AXIS", StringComparison.Ordinal))];
            if (input.Count >= count || DateTime.UtcNow >= deadline)
            {
                return input;
            }

            await Task.Delay(20);
        }
    }
}
