namespace Markwardt.AutoSystem.Tests;

/// <summary>Keeps the tests away from the data of an installed Auto System on the machine they run on.</summary>
internal static class TestDataGuard
{
    /// <summary>Points <c>AUTOSYS_DATA</c> at a temporary folder unless the run already names one.</summary>
    [ModuleInitializer]
    internal static void Guard()
    {
        if (Environment.GetEnvironmentVariable("AUTOSYS_DATA") is null)
        {
            Environment.SetEnvironmentVariable("AUTOSYS_DATA", Path.Combine(Path.GetTempPath(), "autosys-test-data"));
        }
    }
}
