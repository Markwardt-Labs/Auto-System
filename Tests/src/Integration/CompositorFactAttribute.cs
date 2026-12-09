namespace Markwardt.AutoSystem.Tests;

/// <summary>A fact that is skipped when the compositor cannot be run on this machine.</summary>
public sealed class CompositorFactAttribute : FactAttribute
{
    /// <summary>Creates the attribute.</summary>
    public CompositorFactAttribute()
        => Skip = ChrootRoot.SkipReason;
}
