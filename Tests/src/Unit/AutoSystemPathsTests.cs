namespace Markwardt.AutoSystem.Tests;

public sealed class AutoSystemPathsTests
{
    [Fact]
    public void TheNamedDataFolderComesFirst()
        => Assert.Equal("/x", AutoSystemPaths.FromEnvironment(name => name == "AUTOSYS_DATA" ? "/x" : null, _ => true).DataDirectory);

    [Fact]
    public void WithoutANameTheMachinesDataFolderIsUsedWhenItExists()
    {
        Assert.Equal("/var/lib/auto-system", AutoSystemPaths.FromEnvironment(_ => null, folder => folder == "/var/lib/auto-system").DataDirectory);
        Assert.NotEqual("/var/lib/auto-system", AutoSystemPaths.FromEnvironment(_ => null, _ => false).DataDirectory);
    }
}
