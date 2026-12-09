namespace Markwardt.ControlScript;

/// <summary>
/// Decides which protocol methods a runtime serves, as the remote control rule of the trust model requires.
/// </summary>
internal interface IRemoteControlPolicy
{
    /// <summary>
    /// Checks a request against the rule.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <exception cref="IpcException">The method is refused with the kind <c>PermissionError</c>.</exception>
    void Authorize(IpcRequest request);
}

/// <inheritdoc />
internal sealed class RemoteControlPolicy(bool headless, bool remoteControl) : IRemoteControlPolicy
{
    private readonly HashSet<string> guarded = new(["eval", "call", "input", "store", "storage"], StringComparer.Ordinal);

    /// <inheritdoc />
    public void Authorize(IpcRequest request)
    {
        if (headless || remoteControl)
        {
            return;
        }

        bool stateInspection = request.Method == "inspect" && request.Parameters["state"]?.GetValueKind() == JsonValueKind.True;
        if (guarded.Contains(request.Method) || stateInspection)
        {
            throw new IpcException(IpcErrorCode.ApplicationError, $"'{request.Method}' is refused on this runtime because remoteControl is not enabled in config.json; use a headless runtime (ctrl daemon --headless --runtime agent)", "PermissionError");
        }
    }
}
