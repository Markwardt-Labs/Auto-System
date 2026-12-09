namespace Markwardt.ControlScript.Tests;

public sealed class CliServicesTests
{
    [Fact]
    public void TheFormatterIsSharedAndFormatsWithoutTheTooling()
    {
        CliServices services = new(new FakeEnvironment("/work"));

        FormatResult result = services.Formatter.Format("/work/Main.ctrl", "function Main()\n  Print(\"hi\")\n");

        Assert.True(result.Succeeded);
        Assert.False(result.Changed);
        Assert.Same(services.Formatter, services.Formatter);
    }

    [Fact]
    public void AToolingOverrideSuppliesTheFormatter()
    {
        Mock<IToolingServices> tooling = new();
        Mock<IFormatter> formatter = new();
        tooling.SetupGet(item => item.Formatter).Returns(formatter.Object);
        CliServices services = new(new FakeEnvironment("/work"), new CliServiceOverrides { Tooling = tooling.Object });

        Assert.Same(formatter.Object, services.Formatter);
    }
}
