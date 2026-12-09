namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class InterpreterExampleRunTests
{
    private string Root()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !Directory.Exists(Path.Combine(directory, "Examples")))
        {
            directory = Path.GetDirectoryName(directory);
        }

        return directory ?? throw new InvalidOperationException("The repository root was not found");
    }

    private async Task<(ScriptHarness Harness, MainResult Result)> Run(string relative, params string[] arguments)
    {
        ScriptHarness harness = new(moduleSource: new FileModuleSource());
        IScriptProgram program = await harness.Load(Path.Combine(Root(), "Examples", relative), arguments);
        await program.Initialize();
        return (harness, await program.RunMain());
    }

    [Fact]
    public async Task GreetingPrintsTheDefaultGreeting()
    {
        (ScriptHarness harness, MainResult result) = await Run("Greeting.ctrl");

        Assert.Equal(MainOutcome.Completed, result.Outcome);
        Assert.Equal(["Hello, world!"], harness.Printed);
    }

    [Fact]
    public async Task GreetingBindsNamedOptionsAndFlags()
    {
        (ScriptHarness harness, _) = await Run("Greeting.ctrl", "Ada", "--shout");

        Assert.Equal(["HELLO, ADA!"], harness.Printed);
    }

    [Fact]
    public async Task GreetingHelpPrintsUsageFromTheDocComment()
    {
        (ScriptHarness harness, MainResult result) = await Run("Greeting.ctrl", "--help");

        Assert.Equal(MainOutcome.Help, result.Outcome);
        Assert.Empty(harness.Printed);
        Assert.Contains("Prints a greeting.", result.UsageText);
        Assert.Contains("who to greet", result.UsageText);
        Assert.Contains("--no-shout", result.UsageText);
    }

    [Theory]
    [InlineData("Language/Basics.ctrl")]
    [InlineData("Language/ControlFlow.ctrl")]
    [InlineData("Language/Modules/Main.ctrl")]
    [InlineData("Language/Data.ctrl")]
    public async Task PureExamplesRunToCompletion(string relative)
    {
        (ScriptHarness harness, MainResult result) = await Run(relative);

        Assert.True(result.Outcome == MainOutcome.Completed, string.Join('\n', harness.Printed));
        Assert.NotEmpty(harness.Printed);
    }

    [Fact]
    public async Task FunctionsBindsTheDocumentedCommandLine()
    {
        (ScriptHarness harness, MainResult result) = await Run("Language/Functions.ctrl", "Corner", "--rate", "0.1", "--rounding", "down", "--verbose", "prices.txt");

        Assert.Equal(MainOutcome.Completed, result.Outcome);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal("Corner: prices.txt", harness.Printed[0]);
        Assert.Equal("1. coffee     $3.50", harness.Printed[2]);
        Assert.Contains("5. Total     $11.60", harness.Printed);
        Assert.Contains("QUIET 8 120 3", harness.Printed);
        Assert.Contains("Recorded receipt", harness.Printed);
    }

    [Fact]
    public async Task FunctionsReportsMissingRequiredArgumentsAsAUsageError()
    {
        (ScriptHarness harness, MainResult result) = await Run("Language/Functions.ctrl");

        Assert.Equal(MainOutcome.UsageError, result.Outcome);
        Assert.Equal(64, result.ExitCode);
        Assert.Contains("Missing the required argument 'label'", result.ErrorMessage);
        Assert.Contains("--rounding <rounding>", result.UsageText);
        Assert.Contains("Prints a priced receipt.", result.UsageText);
        Assert.Empty(harness.Printed);
    }

    [Fact]
    public async Task FunctionsExitsWithTheUsageErrorCodeWhenCountIsTooSmall()
    {
        (ScriptHarness harness, MainResult result) = await Run("Language/Functions.ctrl", "Corner", "--count", "0");

        Assert.Equal(64, result.ExitCode);
        Assert.Equal(["count must be at least 1"], harness.Errors);
    }

    [Fact]
    public async Task ModulesExampleLoadsTheImportGraphAsOneSnapshot()
    {
        ScriptHarness harness = new(moduleSource: new FileModuleSource());

        IScriptProgram program = await harness.Load(Path.Combine(Root(), "Examples", "Language", "Modules", "Main.ctrl"));

        Assert.Equal(["Geometry.ctrl", "Strings.ctrl", "Main.ctrl"], program.Modules.Select(module => Path.GetFileName(module.Snapshot.Path)));
        Assert.All(program.Modules, module => Assert.Equal(64, module.Snapshot.Hash.Length));
    }

    [Fact]
    public async Task EveryExampleLoadsAndHoistsItsDefinitions()
    {
        string[] files = Directory.GetFiles(Path.Combine(Root(), "Examples"), "*.ctrl", SearchOption.AllDirectories);
        List<string> failures = [];

        foreach (string file in files.Order())
        {
            try
            {
                ScriptHarness harness = new(moduleSource: new FileModuleSource());
                IScriptProgram program = await harness.Load(file);
                Assert.NotEmpty(program.Definitions);
            }
            catch (Exception exception) when (exception is ProgramLoadException or Xunit.Sdk.XunitException)
            {
                failures.Add($"{Path.GetFileName(file)}: {exception.Message}");
            }
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }
}
