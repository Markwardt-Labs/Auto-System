namespace Markwardt.ControlScript;

/// <summary>
/// What the running desktop session offers: its kind, its backend and the capability set with the reasons for what is missing.
/// </summary>
internal sealed record DesktopProfile
{
    /// <summary>
    /// Gets the session.
    /// </summary>
    public required DesktopSession Session { get; init; }

    /// <summary>
    /// Gets the backend that acts on other applications.
    /// </summary>
    public required IDesktopBackend Backend { get; init; }

    /// <summary>
    /// Gets the <c>DesktopCapability</c> member names the session provides.
    /// </summary>
    public required IReadOnlySet<string> Capabilities { get; init; }

    /// <summary>
    /// Gets why each missing capability is missing.
    /// </summary>
    public IReadOnlyDictionary<string, string> Reasons { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Requires a capability.
    /// </summary>
    /// <param name="capability">The capability member name.</param>
    /// <exception cref="ScriptException">An <c>UnsupportedError</c> naming the capability and the reason.</exception>
    public void Require(string capability)
    {
        if (!Capabilities.Contains(capability))
        {
            string reason = Reasons.GetValueOrDefault(capability) ?? "this desktop session does not provide it";
            throw ScriptException.UnsupportedError($"The {capability} capability is not available: {reason}", MapValue.Of([new("Capability", capability)]));
        }
    }
}
