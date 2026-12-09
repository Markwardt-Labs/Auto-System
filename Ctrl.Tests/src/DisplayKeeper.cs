namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Holds one X connection open for the life of the test process.
/// </summary>
internal static class DisplayKeeper
{
    private static nint connection;

    /// <summary>
    /// Opens the connection once. Xvfb resets itself whenever its last client disconnects, and SDL then fails to initialize with "No available video device" while the server restarts, which under load flaked whichever display test ran next; a permanent client prevents the reset.
    /// </summary>
    internal static void Hold()
    {
        if (connection != 0 || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
        {
            return;
        }

        try
        {
            connection = XOpenDisplay(0);
        }
        catch (Exception failure) when (failure is DllNotFoundException or EntryPointNotFoundException)
        {
            connection = 0;
        }
    }

    [DllImport("libX11.so.6")]
    private static extern nint XOpenDisplay(nint name);
}
