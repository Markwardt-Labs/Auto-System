namespace Markwardt.ControlScript.Tests;

public sealed class ProgramFileTests
{
    [Fact]
    public async Task RunWritesUsageToRealFile()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".txt");

        try
        {
            await using (StreamWriter writer = new(path))
            {
                Assert.Equal(0, Program.Run([], writer));
            }

            Assert.StartsWith("Usage: ctrl", await File.ReadAllTextAsync(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
