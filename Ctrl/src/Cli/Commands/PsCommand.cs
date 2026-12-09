namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl ps</c>: lists the instances of the runtime.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class PsCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new() { Name = "ps", Usage = "ps [--json]", Summary = "Lists instances with id, name, file, description, status, start time and window count", MaximumPositionals = 0 };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        JsonNode? list = null;
        await using (IIpcClient? client = await services.Runtime.Optional(invocation, cancellation))
        {
            if (client is not null)
            {
                list = await client.Call("list", null, cancellation);
            }
        }

        JsonArray instances = list?["instances"]?.AsArray() ?? [];
        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, new JsonObject { ["instances"] = instances.DeepClone() });
            return (int)ExitCode.Success;
        }

        if (instances.Count == 0)
        {
            invocation.Output.WriteLine(IsMissing(list) ? "no runtime is running" : "no instances");
            return (int)ExitCode.Success;
        }

        foreach (JsonNode? node in instances)
        {
            JsonObject instance = node!.AsObject();
            string description = instance["description"]?.GetValueKind() == JsonValueKind.String ? instance["description"]!.GetValue<string>() : string.Empty;
            string name = instance["name"]?.GetValueKind() == JsonValueKind.String ? instance["name"]!.GetValue<string>() : string.Empty;
            string line = $"{instance["id"]} {(name.Length > 0 ? name.Untrusted() : name)} {instance["status"]} {instance["startedAt"]} windows={instance["windows"]} {instance["file"]}";
            invocation.Output.WriteLine(description.Length > 0 ? $"{line}  {description.Untrusted()}" : line);
        }

        return (int)ExitCode.Success;
    }

    private bool IsMissing(JsonNode? list)
        => list is null;
}
