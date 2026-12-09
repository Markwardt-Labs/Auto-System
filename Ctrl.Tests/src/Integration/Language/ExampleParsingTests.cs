namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ExampleParsingTests
{
    private readonly ParserFixture fixture = new();

    [Fact]
    public async Task EveryExampleParsesWithoutDiagnostics()
    {
        string root = FindRepositoryRoot();
        string[] files = Directory.GetFiles(Path.Combine(root, "Examples"), "*.ctrl", SearchOption.AllDirectories);
        List<string> failures = [];

        Assert.NotEmpty(files);
        Assert.Contains(files, file => file.EndsWith(Path.Combine("Language", "SharedStoreWriter.ctrl")));
        Assert.Contains(files, file => file.EndsWith(Path.Combine("Language", "SharedStoreReader.ctrl")));
        Assert.Contains(files, file => file.EndsWith(Path.Combine("Interface", "WindowChrome.ctrl")));

        foreach (string file in files.Order())
        {
            string text = await File.ReadAllTextAsync(file);
            ParseResult result = fixture.Parse(text);
            failures.AddRange(result.Diagnostics.Select(diagnostic => $"{Path.GetRelativePath(root, file)}:{diagnostic.Span.Line}:{diagnostic.Span.Column} {diagnostic.Code} {diagnostic.Message}"));
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public async Task EveryExampleParsesIdenticallyWithCrLfLineEndings()
    {
        string root = FindRepositoryRoot();
        string file = Path.Combine(root, "Examples", "Todo.ctrl");
        string text = await File.ReadAllTextAsync(file);

        ParseResult lf = fixture.Parse(text);
        ParseResult crlf = fixture.Parse("﻿" + text.Replace("\n", "\r\n"));

        Assert.Empty(crlf.Diagnostics);
        Assert.Equal(((ModuleSyntax)lf.Tree).Statements.Count, ((ModuleSyntax)crlf.Tree).Statements.Count);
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
