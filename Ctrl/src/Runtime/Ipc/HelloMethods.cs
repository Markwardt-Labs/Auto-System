namespace Markwardt.ControlScript;

/// <summary>
/// The <c>hello</c> method that checks the protocol version before anything else is sent.
/// </summary>
/// <param name="limits">The protocol limits.</param>
/// <param name="runtimeVersion">The runtime version.</param>
/// <param name="runtimeName">The runtime name.</param>
/// <param name="headless">Whether the runtime has no display.</param>
internal sealed class HelloMethods(IpcLimits limits, string runtimeVersion, string runtimeName, bool headless) : IIpcMethodGroup
{
    /// <inheritdoc />
    public void Register(IIpcMethodTable table)
        => table.Register("hello", Hello);

    private ValueTask<JsonNode?> Hello(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        int? protocol = request.Parameters.OptionalInteger("protocol");
        if (protocol != limits.ProtocolVersion)
        {
            throw new IpcException(IpcErrorCode.ApplicationError, $"Protocol mismatch: the client speaks version {(protocol?.ToString(CultureInfo.InvariantCulture) ?? "none")} and the runtime speaks version {limits.ProtocolVersion}", "ValueError");
        }

        return ValueTask.FromResult<JsonNode?>(new JsonObject
        {
            ["protocol"] = limits.ProtocolVersion,
            ["runtimeVersion"] = runtimeVersion,
            ["runtime"] = runtimeName,
            ["headless"] = headless,
        });
    }
}
