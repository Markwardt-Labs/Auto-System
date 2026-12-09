namespace Markwardt.ControlScript;

/// <summary>
/// The <c>TerminalSession</c> handle.
/// </summary>
/// <param name="session">The running session.</param>
/// <param name="resources">The scope of the instance that opened it, which closes it when the instance stops.</param>
internal sealed class TerminalSessionValue(ITerminalSession session, IResourceScope resources) : HandleValue, IAsyncDisposable
{
    /// <summary>
    /// Gets the session.
    /// </summary>
    public ITerminalSession Session { get; } = session;

    /// <inheritdoc />
    public override string TypeName => "TerminalSession";

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        resources.Release(this);
        await Session.DisposeAsync();
    }
}
