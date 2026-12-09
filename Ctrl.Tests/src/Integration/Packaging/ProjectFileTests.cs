namespace Markwardt.ControlScript.Tests;

public sealed class ProjectFileTests
{
    private string Root()
        => Path.GetDirectoryName(UiHarness.Examples())!;

    [Fact]
    public void TheRuntimeTargetsLinuxOnlyBecauseItUsesUnixSocketsAndXdgFolders()
    {
        System.Xml.Linq.XDocument project = System.Xml.Linq.XDocument.Load(Path.Combine(Root(), "Ctrl", "Ctrl.csproj"));

        string identifiers = project.Descendants("RuntimeIdentifiers").Single().Value;

        Assert.Equal("linux-x64", identifiers);
    }

    [Fact]
    public void TheLockFileResolvesNothingForOtherPlatforms()
    {
        string lockFile = File.ReadAllText(Path.Combine(Root(), "Ctrl", "packages.lock.json"));

        Assert.DoesNotContain("/win-", lockFile, StringComparison.Ordinal);
        Assert.Contains("net10.0/linux-x64", lockFile, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryShippedPackageHasANotice()
    {
        using JsonDocument lockFile = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "Ctrl", "packages.lock.json")));
        string notices = File.ReadAllText(Path.Combine(Root(), "THIRD-PARTY-NOTICES.txt"));
        string[] direct = [.. lockFile.RootElement.GetProperty("dependencies").GetProperty("net10.0/linux-x64").EnumerateObject().Where(package => package.Value.GetProperty("type").GetString() == "Direct").Select(package => package.Name)];

        Assert.NotEmpty(direct);
        Assert.All(direct, package => Assert.Contains(package, notices, StringComparison.Ordinal));
    }
}
