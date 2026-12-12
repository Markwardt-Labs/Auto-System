namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Log</c> namespace.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="sink">The log sink.</param>
/// <param name="clock">The clock.</param>
internal sealed class LogLibrary(IInstanceContextAccessor accessor, ILogSink sink, IClock clock) : IBuiltinLibrary
{
    private async ValueTask<ScriptValue> Write(string level, BoundArguments arguments, CancellationToken cancellation = default)
    {
        await sink.Write(new LogEntry
        {
            Time = clock.Now,
            Instance = accessor.Current.Name,
            Level = level,
            Message = arguments[0].ToText(),
            Data = arguments.IsNull(1) ? null : arguments[1],
        }, cancellation);
        return NullValue.Instance;
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.Register(HostRecords.LogEntryRecord);
        foreach (string level in new[] { "Debug", "Information", "Warning", "Error" })
        {
            registry.FunctionTaskSlot("Log", $"{level}(message, data = null)", $"Writes a {level.ToLowerInvariant()} entry to the instance log.", async (arguments, cancellation) => await Write(level, arguments, cancellation));
        }
    }
}
