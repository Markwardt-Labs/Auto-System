namespace Markwardt.AutoSystem.Tests;

/// <summary>A rescue console that answers from a list and keeps what was written.</summary>
internal sealed class FakeRescueConsole : IRescueConsole
{
    private readonly StringBuilder written = new();

    /// <summary>Gets the lines the user will type; <see langword="null" /> is the Escape key. When they run out the wait goes on until cancelled.</summary>
    public Queue<string?> Lines { get; } = new();

    /// <summary>Gets the prompts that were shown.</summary>
    public List<string> Prompts { get; } = [];

    /// <summary>Gets or sets what decides whether the user is pressing Escape.</summary>
    public Func<bool> Interrupting { get; set; } = () => false;

    /// <summary>Gets everything written.</summary>
    public string Text
    {
        get
        {
            lock (written)
            {
                return written.ToString();
            }
        }
    }

    /// <summary>Gets how often the password was asked for.</summary>
    public int Unlocks { get; private set; }

    /// <inheritdoc />
    public void Write(string text)
    {
        lock (written)
        {
            written.Append(text);
        }
    }

    /// <inheritdoc />
    public void WriteLine(string text = "")
        => Write(text + "\n");

    /// <inheritdoc />
    public void Clear()
    {
    }

    /// <inheritdoc />
    public async Task<string?> ReadLine(string prompt, bool secret = false, CancellationToken cancellation = default)
    {
        Prompts.Add(prompt);
        if (Lines.TryDequeue(out string? line))
        {
            return line;
        }

        await Task.Delay(Timeout.Infinite, cancellation);
        return null;
    }

    /// <inheritdoc />
    public Task<bool> Interrupted(CancellationToken cancellation = default)
        => Task.FromResult(Interrupting());

    /// <inheritdoc />
    public Task WaitForEnter(CancellationToken cancellation = default)
        => Task.CompletedTask;

    /// <inheritdoc />
    public Task Unlock(CancellationToken cancellation = default)
    {
        Unlocks++;
        return Task.CompletedTask;
    }
}
