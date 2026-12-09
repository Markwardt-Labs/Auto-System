namespace Markwardt.ControlScript;

/// <summary>
/// The <c>inspect</c>, <c>screenshot</c> and <c>input</c> methods against the windows of an instance.
/// </summary>
/// <param name="gateway">The instance gateway.</param>
/// <param name="parser">Parses the Ui input.</param>
internal sealed class UiMethods(IInstanceGateway gateway, IUiInputParser parser) : IIpcMethodGroup
{
    /// <inheritdoc />
    public void Register(IIpcMethodTable table)
    {
        table.Register("inspect", Inspect);
        table.Register("screenshot", Screenshot);
        table.Register("input", Input);
    }

    private async ValueTask<JsonNode?> Inspect(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
        => new JsonObject
        {
            ["outline"] = await gateway.Inspect(request.Parameters.RequiredString("target"), request.Parameters.OptionalString("window"), request.Parameters.Flag("state"), cancellation),
            ["untrusted"] = true,
        };

    private async ValueTask<JsonNode?> Screenshot(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
        => new JsonObject { ["path"] = await gateway.Screenshot(request.Parameters.RequiredString("target"), request.Parameters.OptionalString("window"), request.Parameters.OptionalString("path"), cancellation) };

    private async ValueTask<JsonNode?> Input(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
    {
        InputRequest input = new()
        {
            Instance = request.Parameters.RequiredString("target"),
            Window = request.Parameters.OptionalString("window"),
            Action = parser.Parse(request.Parameters.RequiredString("action"), request.Parameters.Strings("arguments")),
        };
        IReadOnlyList<string> changed = await gateway.Input(input, cancellation);
        return new JsonObject { ["changed"] = new JsonArray([.. changed.Select(line => (JsonNode?)JsonValue.Create(line))]), ["untrusted"] = true };
    }
}
