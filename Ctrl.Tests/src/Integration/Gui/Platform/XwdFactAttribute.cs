namespace Markwardt.ControlScript.Tests;

/// <summary>
/// A <see cref="DisplayFactAttribute" /> test that also needs the <c>xwd</c> screen dump tool.
/// </summary>
public sealed class XwdFactAttribute : FactAttribute
{
    public XwdFactAttribute()
    {
        DisplayFactAttribute display = new();
        Skip = display.Skip;
        if (Skip is null && !(Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(':').Any(directory => File.Exists(Path.Combine(directory, "xwd"))))
        {
            Skip = "xwd is not installed.";
        }
    }
}
