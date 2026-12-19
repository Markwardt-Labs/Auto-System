namespace Markwardt.AutoSystem.Tests;

/// <summary>Every command of the shell is explained to the agent and in the usage guide, so a new one cannot be forgotten.</summary>
public sealed class CommandDocumentationTests
{
    public static IEnumerable<object[]> Commands()
        => Directory.GetFiles(Path.Combine(ChrootRoot.Repository, "System", "Commands"), "*.ctrl")
            .Select(path => "auto-" + Path.GetFileNameWithoutExtension(path).ToLowerInvariant())
            .Order()
            .Select(command => new object[] { command });

    [Theory]
    [MemberData(nameof(Commands))]
    public void TheAgentManualNamesTheCommand(string command)
        => Assert.Contains(command, MachineManual.Text, StringComparison.Ordinal);

    [Theory]
    [MemberData(nameof(Commands))]
    public void TheUsageGuideShowsTheCommand(string command)
        => Assert.Contains(command, File.ReadAllText(Path.Combine(ChrootRoot.Repository, "Docs", "Usage.md")), StringComparison.Ordinal);
}
