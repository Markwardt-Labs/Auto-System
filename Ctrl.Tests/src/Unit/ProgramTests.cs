namespace Markwardt.ControlScript.Tests;

public sealed class ProgramTests
{
    [Fact]
    public void RunWithVersionFlagPrintsVersion()
    {
        StringWriter output = new();

        int exitCode = Program.Run(["--version"], output);

        Assert.Equal(0, exitCode);
        Assert.Equal(Program.GetVersion() + Environment.NewLine, output.ToString());
    }
}
