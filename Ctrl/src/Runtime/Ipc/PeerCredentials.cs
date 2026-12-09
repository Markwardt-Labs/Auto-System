namespace Markwardt.ControlScript;

/// <summary>
/// Reads the user ids that the socket permission model relies on.
/// </summary>
internal interface IPeerCredentials
{
    /// <summary>
    /// Gets the effective user id of this process.
    /// </summary>
    int CurrentUser { get; }

    /// <summary>
    /// Reads the user id of the process at the other end of a connected Unix socket.
    /// </summary>
    /// <param name="socket">The connected socket.</param>
    /// <returns>The peer's user id, or null when the system does not report it.</returns>
    int? PeerUser(Socket socket);
}

/// <summary>
/// The default credential reader, on <c>geteuid(2)</c> and <c>SO_PEERCRED</c>.
/// </summary>
internal sealed class PeerCredentials : IPeerCredentials
{
    [DllImport("libc", EntryPoint = "geteuid")]
    private static extern uint NativeEffectiveUser();

    private readonly int socketLevel = 1;
    private readonly int peerCredentialOption = 17;

    /// <inheritdoc />
    public int CurrentUser => (int)NativeEffectiveUser();

    /// <inheritdoc />
    public int? PeerUser(Socket socket)
    {
        try
        {
            byte[] buffer = new byte[12];
            socket.GetRawSocketOption(socketLevel, peerCredentialOption, buffer);
            return BitConverter.ToInt32(buffer, 4);
        }
        catch (Exception exception) when (exception is SocketException or PlatformNotSupportedException)
        {
            return null;
        }
    }
}
