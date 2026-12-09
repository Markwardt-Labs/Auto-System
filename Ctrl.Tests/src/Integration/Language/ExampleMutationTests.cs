namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ExampleMutationTests
{
    private readonly ParserFixture fixture = new();

    [Fact]
    public async Task DamagedExamplesNeverThrowAndErrorsPointInsideTheText()
    {
        string root = FindRepositoryRoot();
        int stride = 53;
        int parsed = 0;

        foreach (string file in Directory.GetFiles(Path.Combine(root, "Examples"), "*.ctrl", SearchOption.AllDirectories))
        {
            string text = await File.ReadAllTextAsync(file);

            for (int index = 0; index < text.Length; index += stride)
            {
                foreach (string mutant in new[] { text.Remove(index, 1), text.Insert(index, "(") })
                {
                    ParseResult result = fixture.Parse(mutant);
                    parsed++;

                    Assert.NotNull(result.Tree);
                    Assert.All(result.Diagnostics, diagnostic => Assert.InRange(diagnostic.Span.Start.Offset, 0, mutant.Length));
                }
            }
        }

        Assert.True(parsed > 100);
    }

    private string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AutoSystem.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("AutoSystem.slnx was not found above the test assembly");
    }
}
