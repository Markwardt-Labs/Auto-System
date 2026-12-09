namespace Markwardt.ControlScript;

/// <summary>
/// Serves one protocol method.
/// </summary>
/// <param name="request">The request.</param>
/// <param name="session">The connection the request arrived on.</param>
/// <param name="cancellation">Cancelled when the connection closes or the runtime stops.</param>
/// <returns>The JSON result.</returns>
internal delegate ValueTask<JsonNode?> IpcHandler(IpcRequest request, IIpcSession session, CancellationToken cancellation = default);
