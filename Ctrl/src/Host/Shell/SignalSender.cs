namespace Markwardt.ControlScript;

/// <summary>
/// Sends POSIX signals to processes, and finds their descendants.
/// </summary>
internal interface ISignalSender
{
    /// <summary>
    /// Sends a signal to one process.
    /// </summary>
    /// <param name="processId">The process id.</param>
    /// <param name="signal">The signal number.</param>
    /// <returns>Whether the signal was delivered.</returns>
    bool Send(int processId, int signal);

    /// <summary>
    /// Sends a signal to a process and every descendant of it, children first so that a parent cannot respawn them.
    /// </summary>
    /// <param name="processId">The root process id.</param>
    /// <param name="signal">The signal number.</param>
    void SendToTree(int processId, int signal);

    /// <summary>
    /// Converts a <c>Signal</c> member to its number.
    /// </summary>
    /// <param name="signal">The member.</param>
    /// <returns>The signal number.</returns>
    int Number(EnumerationMember signal);
}

/// <summary>
/// The default signal sender, on <c>kill(2)</c> and <c>/proc</c>.
/// </summary>
internal sealed class SignalSender : ISignalSender
{
    [DllImport("libc", EntryPoint = "kill", SetLastError = true)]
    private static extern int NativeKill(int processId, int signal);

    private List<int> Children(int processId)
    {
        List<int> result = [];
        try
        {
            foreach (string directory in Directory.EnumerateDirectories("/proc"))
            {
                if (!int.TryParse(Path.GetFileName(directory), NumberStyles.None, CultureInfo.InvariantCulture, out int candidate))
                {
                    continue;
                }

                try
                {
                    string stat = File.ReadAllText(Path.Combine(directory, "stat"));
                    int close = stat.LastIndexOf(')');
                    string[] fields = stat[(close + 2)..].Split(' ');
                    if (fields.Length > 1 && int.Parse(fields[1], CultureInfo.InvariantCulture) == processId)
                    {
                        result.Add(candidate);
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException)
                {
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }

        return result;
    }

    private void Collect(int processId, List<int> order)
    {
        foreach (int child in Children(processId))
        {
            Collect(child, order);
        }

        order.Add(processId);
    }

    /// <inheritdoc />
    public bool Send(int processId, int signal)
        => NativeKill(processId, signal) == 0;

    /// <inheritdoc />
    public void SendToTree(int processId, int signal)
    {
        List<int> order = [];
        Collect(processId, order);
        foreach (int id in order)
        {
            Send(id, signal);
        }
    }

    /// <inheritdoc />
    public int Number(EnumerationMember signal)
        => signal.Name switch
        {
            "Interrupt" => 2,
            "Hangup" => 1,
            "Kill" => 9,
            "Stop" => 19,
            "Continue" => 18,
            _ => 15,
        };
}
