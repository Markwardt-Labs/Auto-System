namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Marks a test that needs a real display server and is skipped when none is available. To keep tests off the real desktop it only runs under <c>xvfb-run</c> (recognized by its <c>XAUTHORITY</c> file), or when <c>CTRL_TEST_DISPLAY=1</c> says that <c>DISPLAY</c> is a virtual one.
/// </summary>
public sealed class DisplayFactAttribute : FactAttribute
{
    public DisplayFactAttribute()
    {
        string? display = Environment.GetEnvironmentVariable("DISPLAY");
        string authority = Environment.GetEnvironmentVariable("XAUTHORITY") ?? string.Empty;
        bool declaredVirtual = Environment.GetEnvironmentVariable("CTRL_TEST_DISPLAY") == "1" || authority.Contains("xvfb-run", StringComparison.Ordinal);
        if (string.IsNullOrEmpty(display))
        {
            Skip = "No display server: DISPLAY is not set. Run with xvfb-run -a.";
        }
        else if (!declaredVirtual)
        {
            Skip = "DISPLAY is not known to be virtual. Run with xvfb-run -a, or set CTRL_TEST_DISPLAY=1 for a virtual display.";
        }
    }
}
