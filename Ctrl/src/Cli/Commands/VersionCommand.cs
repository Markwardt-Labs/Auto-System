namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl version</c>: prints the product version.
/// </summary>
/// <param name="version">The runtime version.</param>
internal sealed class VersionCommand(string version) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new() { Name = "version", Usage = "version", Summary = "Prints the version", MaximumPositionals = 0 };

    /// <inheritdoc />
    public ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        invocation.Output.WriteLine(invocation.Format == OutputFormat.Json ? new JsonObject { ["version"] = version }.ToJsonString() : version);
        return ValueTask.FromResult((int)ExitCode.Success);
    }
}
