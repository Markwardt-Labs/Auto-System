namespace Markwardt.ControlScript;

/// <summary>
/// Gives synchronous access to the desktop profile, probing the session the first time it is needed.
/// </summary>
internal interface IDesktopProvider
{
    /// <summary>
    /// Gets the profile of the running session. The first access probes the session and blocks for the probe, because <c>Desktop.Supports</c> and the other capability functions are synchronous.
    /// </summary>
    DesktopProfile Profile { get; }
}

/// <inheritdoc />
/// <param name="prober">Probes the session.</param>
internal sealed class DesktopProvider(IDesktopProber prober) : IDesktopProvider
{
    private readonly Lazy<DesktopProfile> profile = new(() => Task.Run(async () => await prober.Probe()).GetAwaiter().GetResult(), LazyThreadSafetyMode.ExecutionAndPublication);

    /// <inheritdoc />
    public DesktopProfile Profile => profile.Value;
}
