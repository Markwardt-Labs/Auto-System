namespace Markwardt.AutoSystem.Tests;

/// <summary>A fact that is skipped when the compositor cannot be run on this machine.</summary>
public sealed class CompositorFactAttribute : FactAttribute
{
    /// <summary>Creates the attribute.</summary>
    /// <param name="requires">A program the test needs in the build root, or null; the test is skipped without it.</param>
    public CompositorFactAttribute(string? requires = null)
    {
        Skip = ChrootRoot.SkipReason;
        if (Skip is null && requires is not null && !File.Exists(Path.Combine(ChrootRoot.Repository, ".build", "trixie", "usr", "bin", requires)))
        {
            Skip = $"The build root has no {requires}; run `sudo chroot .build/trixie apt-get install {requires}`.";
        }
    }
}
