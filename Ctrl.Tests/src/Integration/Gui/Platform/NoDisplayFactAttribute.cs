namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Marks a test that only makes sense when no display server is reachable, and is skipped otherwise.
/// </summary>
public sealed class NoDisplayFactAttribute : FactAttribute
{
    public NoDisplayFactAttribute()
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            Skip = "A display server is available.";
        }
    }
}
