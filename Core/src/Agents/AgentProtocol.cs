namespace Markwardt.AutoSystem;

/// <summary>What the agent service and its clients agree on. Messages are one JSON object per line: a request has <c>cmd</c> and <c>id</c>, its response <c>id</c>, <c>ok</c> and <c>result</c> or <c>error</c>, and what the service pushes has <c>event</c> and <c>data</c>.</summary>
public static class AgentProtocol
{
    /// <summary>Gets the version of the messages; a client and a service of different versions do not talk.</summary>
    public static int Version => 1;

    /// <summary>Gets where the service of the image listens.</summary>
    public static string DefaultSocket => "/run/auto-agent/agent.sock";

    /// <summary>Gets the variable that names the socket of the service.</summary>
    public static string SocketVariable => "AUTOSYS_AGENT_SOCKET";

    /// <summary>Gets how the values in messages are written.</summary>
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web);

    /// <summary>Gets the socket of the service this machine has, or null when it has none and a program has to run its sessions itself.</summary>
    /// <param name="read">Reads an environment variable.</param>
    public static string? FindSocket(Func<string, string?> read)
    {
        string? named = read(SocketVariable);
        return !string.IsNullOrEmpty(named) ? named : File.Exists(DefaultSocket) ? DefaultSocket : null;
    }
}
