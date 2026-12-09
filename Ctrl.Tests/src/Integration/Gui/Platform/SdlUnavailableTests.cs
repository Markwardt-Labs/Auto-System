namespace Markwardt.ControlScript.Tests;

[Collection("Display")]
[Trait("Category", "NoDisplay")]
public sealed class SdlUnavailableTests
{
    [NoDisplayFact]
    public void CreatingTheSdlPlatformWithoutADisplayFailsWithAClearError()
    {
        PlatformUnavailableException exception = Assert.Throws<PlatformUnavailableException>(() => new SdlPlatform());

        Assert.Contains("SDL video could not start", exception.Message);
    }
}
