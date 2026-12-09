namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Runs the built <c>ctrl</c> against a virtual Wayland compositor and reads the protocol trace of its daemon, so that a
/// break of the Wayland path is noticed although every other display test uses X11.
/// </summary>
[Trait("Category", "Slow")]
[Trait("Category", "Wayland")]
public sealed class WaylandTests
{
    private int Count(string trace, string pattern)
        => Regex.Matches(trace, pattern).Count;

    [ToolFact("mutter", "dbus-daemon")]
    public async Task WindowsAndAnAskedDialogOpenAsWaylandSurfacesWithoutProtocolErrors()
    {
        await using VirtualWayland session = await VirtualWayland.Start();
        string script = session.Write("Windows.ctrl", """
            window Question hidden
              Title: "Asked question"
              Column
                Text "Continue?"

            window MainWindow
              Title: "Wayland main"
              Column
                Text "hello"

            window Frameless
              Title: "Wayland frameless"
              Decorated: false
              Column
                Text "no frame"

            function Ask() => Question.Ask()
            """);
        session.StartDaemon();

        CliResult run = await session.Run("run", script);
        Assert.True(run.Exit == 0, run.Output + run.Error + session.DaemonOutput);
        await session.WaitFor(() => session.DaemonOutput.Contains("set_title(\"Wayland frameless\")", StringComparison.Ordinal), "both startup windows");
        await session.WaitFor(() => Count(session.DaemonOutput, @"wl_surface[@#]\d+\.attach\(wl_buffer") >= 2, "drawn frames");

        string instance = run.Output.Trim();
        using Process asking = session.Command("call", instance, "Ask");
        asking.Start();
        await session.WaitFor(() => session.DaemonOutput.Contains("set_title(\"Asked question\")", StringComparison.Ordinal), "the asked dialog");
        CliResult listed = await session.Run("ps");
        asking.Kill(true);

        Assert.Contains("windows=3", listed.Output);
        Assert.Contains("set_title(\"Wayland main\")", session.DaemonOutput);
        Assert.True(Count(session.DaemonOutput, @"xdg_surface[@#]\d+\.get_toplevel") >= 3, "three toplevel surfaces");

        Assert.Equal(0, (await session.Run("stop", "--all")).Exit);
        Assert.Equal(0, (await session.Run("shutdown")).Exit);
        Assert.Equal(0, Count(session.DaemonOutput, @"wl_display[@#]1\.error"));
    }

    [ToolFact("mutter", "dbus-daemon")]
    public async Task TheDesktopLibraryReportsAWaylandSessionAndRefusesWhatWaylandDenies()
    {
        await using VirtualWayland session = await VirtualWayland.Start();
        string script = session.Write("Probe.ctrl", """
            application
              Permissions: [.ReadWindows]

            function Main()
              Print("session {Desktop.SessionKind}")
              try
                Print(Desktop.Windows().Length)
              catch failure
                Print("{failure.Kind} {failure.Message}")
            """);

        CliResult result = await session.Run(script);

        Assert.True(result.Exit == 0, result.Output + result.Error);
        Assert.Contains("session Wayland", result.Output);
        Assert.Contains("UnsupportedError", result.Output);
        Assert.Contains("ListWindows", result.Output);
    }
}
