namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Keeps every test, and every process a test starts, away from the real desktop.
/// </summary>
internal static class TestEnvironment
{
    /// <summary>
    /// Removes the display variables unless the run is under <c>xvfb-run</c> (recognized by its <c>XAUTHORITY</c> file) or <c>CTRL_TEST_DISPLAY=1</c> declares the display virtual, so that a plain <c>dotnet test</c> can never open a window on the user's own screen.
    /// </summary>
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Isolate()
    {
        Environment.SetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS", "unix:path=/nonexistent/ctrl-test-session-bus");
        Environment.SetEnvironmentVariable("DBUS_SYSTEM_BUS_ADDRESS", "unix:path=/nonexistent/ctrl-test-system-bus");
        if (Environment.GetEnvironmentVariable("AUTOSYS_DATA") is null)
        {
            Environment.SetEnvironmentVariable("AUTOSYS_DATA", Path.Combine(Path.GetTempPath(), "autosys-test-data"));
        }

        string authority = Environment.GetEnvironmentVariable("XAUTHORITY") ?? string.Empty;
        if (Environment.GetEnvironmentVariable("CTRL_TEST_DISPLAY") == "1" || authority.Contains("xvfb-run", StringComparison.Ordinal))
        {
            DisplayKeeper.Hold();
            return;
        }

        Environment.SetEnvironmentVariable("DISPLAY", null);
        Environment.SetEnvironmentVariable("WAYLAND_DISPLAY", null);
        Environment.SetEnvironmentVariable("XAUTHORITY", null);
    }
#pragma warning restore CA2255
}
