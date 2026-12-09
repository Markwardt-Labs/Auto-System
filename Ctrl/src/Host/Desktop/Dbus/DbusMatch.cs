namespace Markwardt.ControlScript;

/// <summary>
/// Selects the signals a subscription receives. An omitted field matches everything.
/// </summary>
internal sealed record DbusMatch
{
    /// <summary>
    /// Gets the sender, a well-known or unique name, or <see langword="null" />.
    /// </summary>
    public string? Sender { get; init; }

    /// <summary>
    /// Gets the object path, or <see langword="null" />.
    /// </summary>
    public string? Path { get; init; }

    /// <summary>
    /// Gets the interface, or <see langword="null" />.
    /// </summary>
    public string? Interface { get; init; }

    /// <summary>
    /// Gets the member, or <see langword="null" />.
    /// </summary>
    public string? Member { get; init; }

    /// <summary>
    /// Gets the match rule text the bus understands.
    /// </summary>
    public string Rule
    {
        get
        {
            List<string> parts = ["type='signal'"];
            Add(parts, "sender", Sender);
            Add(parts, "path", Path);
            Add(parts, "interface", Interface);
            Add(parts, "member", Member);
            return string.Join(',', parts);
        }
    }

    /// <summary>
    /// Tells whether a signal passes the path, interface and member filters. The sender is matched by the bus, because signals carry unique names.
    /// </summary>
    /// <param name="message">The signal.</param>
    /// <returns>Whether it is wanted.</returns>
    public bool Accepts(DbusMessage message)
        => message.Kind == DbusMessageKind.Signal
            && message.Destination is null
            && (Path is null || message.Path == Path)
            && (Interface is null || message.Interface == Interface)
            && (Member is null || message.Member == Member);

    private void Add(List<string> parts, string key, string? value)
    {
        if (value is not null)
        {
            parts.Add($"{key}='{value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "'\\''", StringComparison.Ordinal)}'");
        }
    }
}
