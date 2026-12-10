namespace Markwardt.AutoSystem.Rescue;

/// <summary>The terminal the app talks to the user in. It edits lines itself, so that keys can be seen while an agent works and the screen can be locked at any moment.</summary>
internal interface IRescueConsole
{
    /// <summary>Writes text.</summary>
    /// <param name="text">The text.</param>
    void Write(string text);

    /// <summary>Writes a line.</summary>
    /// <param name="text">The text.</param>
    void WriteLine(string text = "");

    /// <summary>Empties the screen.</summary>
    void Clear();

    /// <summary>Asks for a line.</summary>
    /// <param name="prompt">What is written before the line.</param>
    /// <param name="secret">Whether what is typed is hidden.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The line, or <see langword="null" /> when the user pressed Escape.</returns>
    Task<string?> ReadLine(string prompt, bool secret = false, CancellationToken cancellation = default);

    /// <summary>Looks whether the user pressed Escape or Ctrl+C. Other keys are kept for the next line.</summary>
    /// <param name="cancellation">Cancels a wait for the password.</param>
    Task<bool> Interrupted(CancellationToken cancellation = default);

    /// <summary>Waits for the Enter key and nothing else.</summary>
    /// <param name="cancellation">Cancels the wait.</param>
    Task WaitForEnter(CancellationToken cancellation = default);

    /// <summary>Asks for the password, if one was set, before going on.</summary>
    /// <param name="cancellation">Cancels the wait.</param>
    Task Unlock(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class RescueConsole(IKeySource keys, TextWriter output, IConsoleGuard? guard, TimeSpan? retryDelay = null) : IRescueConsole
{
    private readonly Queue<ConsoleKeyInfo> pending = new();

    /// <inheritdoc />
    public void Write(string text)
    {
        output.Write(text.ReplaceLineEndings("\r\n"));
        output.Flush();
    }

    /// <inheritdoc />
    public void WriteLine(string text = "")
        => Write(text + "\n");

    /// <inheritdoc />
    public void Clear()
    {
        output.Write("\e[H\e[2J\e[3J");
        output.Flush();
    }

    /// <inheritdoc />
    public async Task<string?> ReadLine(string prompt, bool secret = false, CancellationToken cancellation = default)
    {
        await Guard(cancellation);
        return await Edit(prompt, secret, true, cancellation);
    }

    /// <inheritdoc />
    public async Task<bool> Interrupted(CancellationToken cancellation = default)
    {
        await Guard(cancellation);
        while (keys.Poll() is ConsoleKeyInfo key)
        {
            if (IsInterrupt(key))
            {
                pending.Clear();
                return true;
            }

            pending.Enqueue(key);
        }

        return false;
    }

    /// <inheritdoc />
    public async Task WaitForEnter(CancellationToken cancellation = default)
    {
        pending.Clear();
        while (keys.Poll() is not ConsoleKeyInfo key || (key.Key != ConsoleKey.Enter && key.KeyChar is not ('\r' or '\n')))
        {
            await Task.Delay(50, cancellation);
        }
    }

    /// <inheritdoc />
    public async Task Unlock(CancellationToken cancellation = default)
    {
        if (guard is not { Guarded: true })
        {
            return;
        }

        while (true)
        {
            while (guard.Away)
            {
                await Task.Delay(100, cancellation);
            }

            // Nothing typed before the question was shown may answer it.
            pending.Clear();
            string? attempt = await Edit("Password: ", true, false, cancellation);
            if (attempt is not null && guard.Check(attempt))
            {
                return;
            }

            if (attempt is not null)
            {
                WriteLine("That is not the password.");
                await Task.Delay(retryDelay ?? TimeSpan.FromSeconds(2), cancellation);
            }
        }
    }

    private bool IsInterrupt(ConsoleKeyInfo key)
        => key.Key == ConsoleKey.Escape || (key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control)) || key.KeyChar == '\u0003';

    private async Task<bool> Guard(CancellationToken cancellation = default)
    {
        if (guard is not { Guarded: true, Away: true })
        {
            return false;
        }

        Clear();
        await Unlock(cancellation);
        Clear();
        return true;
    }

    private async Task<string?> Edit(string prompt, bool secret, bool guarded, CancellationToken cancellation = default)
    {
        int width = Math.Max(keys.Width, 2);
        int start = prompt.Length - (prompt.LastIndexOf('\n') + 1);
        StringBuilder line = new();
        Write(prompt);
        while (true)
        {
            if (guarded && await Guard(cancellation))
            {
                Write(prompt);
                Echo(secret ? new string('*', line.Length) : line.ToString(), start, width);
            }

            if (!pending.TryDequeue(out ConsoleKeyInfo key))
            {
                if (keys.Poll() is not ConsoleKeyInfo next)
                {
                    await Task.Delay(15, cancellation);
                    continue;
                }

                key = next;
            }

            if (key.Key == ConsoleKey.Enter || key.KeyChar is '\r' or '\n')
            {
                WriteLine();
                return line.ToString();
            }

            if (IsInterrupt(key))
            {
                WriteLine();
                return null;
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (line.Length > 0)
                {
                    Erase(start + line.Length, width);
                    line.Length--;
                }
            }
            else if (key.Key == ConsoleKey.U && key.Modifiers.HasFlag(ConsoleModifiers.Control))
            {
                while (line.Length > 0)
                {
                    Erase(start + line.Length, width);
                    line.Length--;
                }
            }
            else if (!char.IsControl(key.KeyChar))
            {
                Echo(secret ? "*" : key.KeyChar.ToString(), start + line.Length, width);
                line.Append(key.KeyChar);
            }
        }
    }

    // Wrapping is written out, so that where the cursor stands is known when characters are erased.
    private void Echo(string text, int position, int width)
    {
        foreach (char character in text)
        {
            output.Write(character);
            if (++position % width == 0)
            {
                output.Write("\r\n");
            }
        }

        output.Flush();
    }

    private void Erase(int position, int width)
    {
        output.Write(position % width == 0 ? $"\e[A\e[{width}G \e[{width}G" : "\b \b");
        output.Flush();
    }
}
