namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Boot</c> and <c>Tour</c> namespaces: the notice about how the display started with the system log behind it, and whether the user has seen the introduction.
/// </summary>
/// <param name="runtime">The agent layer.</param>
internal sealed class BootLibrary(IAgentRuntime runtime) : IBuiltinLibrary
{
    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.Function("Boot", "Notice()", "What the user should be told about how the display started, or null when it started normally.", _ =>
        {
            runtime.Require("Reading the boot state");
            return runtime.BootState.Notice is { } notice ? new StringValue(notice.Text) : NullValue.Instance;
        }, "Agents");
        registry.Function("Boot", "Dismiss()", "Forgets the notice: an unexpected restart for good, software rendering until the next start.", _ =>
        {
            runtime.Require("Reading the boot state");
            runtime.BootState.Dismiss();
            return NullValue.Instance;
        }, "Agents");
        registry.FunctionTask("Boot", "Log(everything = false, previousBoot = false)", "The newest lines of the system log of this boot or the one before it, as text; warnings and errors only unless everything is true. A sentence says why it could not be read.", async (arguments, cancellation) =>
        {
            runtime.Require("Reading the system log");
            return new StringValue(await runtime.BootLog.Read(arguments.Boolean(0), arguments.Boolean(1), cancellation));
        }, true, "Agents");
        registry.Function("Tour", "Seen()", "Whether the introduction was shown and closed.", _ =>
        {
            runtime.Require("Reading the introduction state");
            return BooleanValue.Of(runtime.Tour.Seen);
        }, "Agents");
        registry.FunctionTask("Tour", "MarkSeen()", "Records that the introduction was shown and closed.", async (_, cancellation) =>
        {
            runtime.Require("Recording the introduction state");
            await runtime.Tour.MarkSeen(cancellation);
            return NullValue.Instance;
        }, true, "Agents");
    }
}
