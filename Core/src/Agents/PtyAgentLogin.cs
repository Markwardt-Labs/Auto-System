namespace Markwardt.AutoSystem;

/// <summary>Runs an agent's sign-in command on a pseudo-terminal and picks the sign-in address out of its output.</summary>
public sealed partial class PtyAgentLogin : IAgentLogin
{
    /// <summary>Removes the terminal control sequences from what a tool printed.</summary>
    /// <param name="raw">The text.</param>
    public static string StripEscapes(string raw)
        => EscapePattern().Replace(raw, string.Empty).Replace("\r", string.Empty, StringComparison.Ordinal);

    internal static string? FindUrl(string cleaned)
    {
        int wrapWidth = 200;
        string[] lines = cleaned.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            Match match = UrlPattern().Match(lines[i]);
            if (!match.Success)
            {
                continue;
            }

            string url = match.Value;
            // A line that fills the terminal width continues on the next line.
            while (match.Index + match.Length == lines[i].TrimEnd().Length && lines[i].TrimEnd().Length >= wrapWidth && i + 1 < lines.Length)
            {
                i++;
                Match next = ContinuationPattern().Match(lines[i]);
                if (!next.Success)
                {
                    break;
                }

                url += next.Value;
                match = next;
            }

            return url;
        }

        return null;
    }

    [GeneratedRegex(@"\x1b\[[0-9;?]*[ -/]*[@-~]|\x1b\][^\x07\x1b]*(\x07|\x1b\\)|\x1b[()][A-Za-z0-9]")]
    private static partial Regex EscapePattern();

    [GeneratedRegex(@"https://[^\s""']+?(?=Paste|\s|$)")]
    private static partial Regex UrlPattern();

    [GeneratedRegex(@"^(?!Paste)\S+?(?=Paste|\s|$)")]
    private static partial Regex ContinuationPattern();

    /// <summary>Starts the sign-in command.</summary>
    /// <param name="command">The program.</param>
    /// <param name="arguments">Its arguments.</param>
    public PtyAgentLogin(string command, IReadOnlyList<string> arguments)
    {
        connection = PtyConnection.Start(new PtyOptions
        {
            Command = command,
            Arguments = arguments,
            Columns = 1000,
            Rows = 40,
            Environment = new Dictionary<string, string?> { ["BROWSER"] = "true", ["TERM"] = "xterm-256color" },
        });
        reader = Task.Run(ReadOutput);
        connection.Exited += code => completion.TrySetResult(code == 0);
    }

    private readonly IPtyConnection connection;
    private readonly StringBuilder text = new();
    private readonly Lock gate = new();
    private readonly Task reader;
    private readonly TaskCompletionSource<bool> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <inheritdoc />
    public event Action? Updated;

    /// <inheritdoc />
    public string? Url { get; private set; }

    /// <inheritdoc />
    public string Output
    {
        get
        {
            lock (gate)
            {
                return text.ToString();
            }
        }
    }

    /// <inheritdoc />
    public Task<bool> Completion => completion.Task;

    /// <inheritdoc />
    public void SubmitCode(string code)
        => connection.Write(Encoding.UTF8.GetBytes(code.Trim() + "\r"));

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        completion.TrySetResult(false);
        try
        {
            Process.GetProcessById(connection.ProcessId).Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
        }

        await Task.WhenAny(reader, Task.Delay(TimeSpan.FromSeconds(2)));
    }

    private async Task ReadOutput()
    {
        byte[] buffer = new byte[4096];
        try
        {
            int read;
            while ((read = await connection.Output.ReadAsync(buffer)) > 0)
            {
                lock (gate)
                {
                    text.Append(Encoding.UTF8.GetString(buffer, 0, read));
                    string cleaned = StripEscapes(text.ToString());
                    text.Clear();
                    text.Append(cleaned);
                    Url ??= FindUrl(cleaned);
                }

                Updated?.Invoke();
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
        }
    }
}
