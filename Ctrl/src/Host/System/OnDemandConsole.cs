namespace Markwardt.ControlScript;

/// <summary>
/// The console of a program with a terminal or a client behind it: standard input is asked for a piece at a time, and only when the script reads, so a script that does not read leaves the input alone, and a read waits without
/// holding up anything else.
/// </summary>
/// <remarks>
/// Nothing is taken from what arrived until a whole read can be answered, so a read that is given up on leaves its text for the next one.
/// </remarks>
internal interface IOnDemandConsole : IConsole
{
    /// <summary>
    /// Gives the console the answer to a request for input.
    /// </summary>
    /// <param name="text">The next piece of input, which may be empty.</param>
    /// <param name="end">Whether the input ended after it.</param>
    void Supply(string text, bool end);
}

/// <summary>
/// The default console of this kind.
/// </summary>
/// <param name="request">Asks for the next piece of input, to be given to the console it is passed. It must not wait for the input.</param>
/// <param name="error">Standard error.</param>
internal sealed class OnDemandConsole(Action<IOnDemandConsole> request, TextWriter error) : IOnDemandConsole
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Channel<(string Text, bool End)> arriving = Channel.CreateUnbounded<(string, bool)>();
    private readonly List<string> held = [];
    private int start;
    private int searched;
    private bool asked;
    private bool ended;
    private bool skipLineFeed;

    /// <inheritdoc />
    public bool IsAttached => true;

    /// <inheritdoc />
    public void Supply(string text, bool end)
        => arriving.Writer.TryWrite((text, end));

    /// <inheritdoc />
    public async ValueTask<string?> ReadLine(CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            while (true)
            {
                if (TakeLine() is { } line)
                {
                    return line;
                }

                if (ended)
                {
                    return held.Count == 0 ? null : TakeAll();
                }

                await Receive(cancellation);
            }
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask<string> ReadAll(CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            while (!ended)
            {
                await Receive(cancellation);
            }

            DropLineFeed();
            return TakeAll();
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask WriteError(string text, CancellationToken cancellation = default)
        => await error.WriteLineAsync(text.AsMemory(), cancellation);

    private async ValueTask Receive(CancellationToken cancellation = default)
    {
        if (!asked)
        {
            asked = true;
            request(this);
        }

        (string text, bool end) = await arriving.Reader.ReadAsync(cancellation);
        asked = false;
        ended |= end;
        if (text.Length > 0)
        {
            held.Add(text);
        }
    }

    // A line ends at \n, \r or \r\n, as for a console that reads a stream. The \n of a \r\n may only arrive with the next piece.
    private void DropLineFeed()
    {
        if (!skipLineFeed || held.Count == 0)
        {
            return;
        }

        skipLineFeed = false;
        if (held[0][start] == '\n')
        {
            Advance(1);
        }
    }

    private string? TakeLine()
    {
        DropLineFeed();
        for (; searched < held.Count; searched++)
        {
            int from = searched == 0 ? start : 0;
            int length = held[searched].AsSpan(from).IndexOfAny('\r', '\n');
            if (length < 0)
            {
                continue;
            }

            int stop = from + length;
            StringBuilder line = new();
            for (int index = 0; index < searched; index++)
            {
                line.Append(held[index].AsSpan(index == 0 ? start : 0));
            }

            line.Append(held[searched].AsSpan(from, length));
            skipLineFeed = held[searched][stop] == '\r';
            held.RemoveRange(0, searched);
            start = 0;
            searched = 0;
            Advance(stop + 1);
            return line.ToString();
        }

        return null;
    }

    private void Advance(int count)
    {
        start += count;
        if (start == held[0].Length)
        {
            held.RemoveAt(0);
            start = 0;
        }
    }

    private string TakeAll()
    {
        StringBuilder all = new();
        for (int index = 0; index < held.Count; index++)
        {
            all.Append(held[index].AsSpan(index == 0 ? start : 0));
        }

        held.Clear();
        start = 0;
        searched = 0;
        return all.ToString();
    }
}
