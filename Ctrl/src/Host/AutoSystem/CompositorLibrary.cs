namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Compositor</c> namespace: the raw control socket of the Auto System compositor (a command with arguments gives a reply map, and the pushed events are a stream) and window thumbnails as PNG files. The typed wrappers over it are scripts.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="link">The compositor connection.</param>
/// <param name="json">Converts between script values and Json.</param>
/// <param name="thumbnails">Converts thumbnails to PNG.</param>
internal sealed class CompositorLibrary(IInstanceContextAccessor accessor, ICompositorLink link, IJsonFormat json, ICompositorThumbnails thumbnails) : IBuiltinLibrary
{
    private IInstanceContext Permitted(string operation)
    {
        IInstanceContext context = accessor.Current;
        context.Permissions.Require("Compositor", operation);
        return context;
    }

    private Dictionary<string, object?> Arguments(ScriptValue value)
    {
        Dictionary<string, object?> arguments = [];
        using JsonDocument document = JsonDocument.Parse(json.Serialize(value));
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw ScriptException.TypeError("The compositor arguments must be a Map");
        }

        foreach (JsonProperty property in document.RootElement.EnumerateObject())
        {
            arguments[property.Name] = property.Value.Clone();
        }

        return arguments;
    }

    private ScriptValue Reply(JsonObject reply)
        => json.Parse(reply.ToJsonString());

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Compositor";
        registry.FunctionTaskSlot(owner, "Call(command, arguments = null)", "Sends one command of the compositor's control protocol with its other fields as a Map, and returns the reply as a Map without the id. A refused command throws a ProcessError carrying the compositor's reason.", async (arguments, cancellation) =>
        {
            Permitted("Talking to the compositor");
            Dictionary<string, object?> fields = arguments.IsNull(1) ? [] : Arguments(arguments[1]);
            return Reply(await link.Call(arguments.Text(0), fields, cancellation));
        }, true, "Compositor");
        registry.FunctionTaskSlot(owner, "Events()", "A Stream of the compositor's pushed events as Maps: each has an event name and its fields, such as window_opened, window_changed, window_closed, focus_changed, mode_changed, outputs_changed, lock_changed and thumbnail.", async (_, cancellation) =>
        {
            IInstanceContext context = Permitted("Receiving compositor events");
            ICompositorSubscription subscription = await link.Subscribe(cancellation);
            context.Resources.Track(subscription);
            StreamHandle stream = new(async next =>
            {
                JsonObject? message = await subscription.Next(next);
                return message is null ? null : Reply(message);
            }, async () =>
            {
                context.Resources.Release(subscription);
                await subscription.DisposeAsync();
            });
            return stream;
        }, true, "Compositor");
        registry.FunctionTaskSlot(owner, "Thumbnail(window)", "The path of a PNG with the current thumbnail of a window, made fresh by the compositor. The file name carries the thumbnail's sequence number, so a changed thumbnail has a new path.", async (arguments, cancellation) =>
        {
            Permitted("Reading a window thumbnail");
            long window = arguments.Integer(0);
            JsonObject reply = await link.Call("thumbnail", new Dictionary<string, object?> { ["window"] = window }, cancellation);
            string source = reply["path"]?.GetValue<string>() ?? throw ScriptException.ProcessError("The compositor returned no thumbnail path");
            return await thumbnails.Convert(window, reply["seq"]?.GetValue<long>() ?? 0, source, cancellation);
        }, true, "Compositor");
        registry.FunctionSlot(owner, "SocketPath()", "The path of the compositor's control socket.", _ => new TextValue(link.SocketPath), "Compositor");
    }
}
