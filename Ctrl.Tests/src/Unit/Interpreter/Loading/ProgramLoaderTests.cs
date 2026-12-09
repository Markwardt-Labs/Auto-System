namespace Markwardt.ControlScript.Tests;

public sealed class ProgramLoaderTests
{
    private readonly ScriptHarness harness = new();

    private async Task<string> Result(string entry, string function = "Main")
    {
        harness.Source.Add("/app/Main.ctrl", entry);
        IScriptProgram program = await harness.Load("/app/Main.ctrl");
        await program.Initialize();
        return (await program.CallFunction(function, CallArguments.Empty)).Describe();
    }

    [Fact]
    public async Task AMergedImportMakesPublicNamesAvailable()
    {
        harness.Source.Add("/app/Helpers.ctrl", "function Double(x) => x * 2\nconstant answer = 42\nenumeration Mood\n  Happy\nrecord Box\n  Size: Integer\n");

        Assert.Equal("[8, 42, Mood.Happy, 3]", await Result("import \"Helpers.ctrl\"\nfunction Main() => [Double(4), answer, Mood.Happy, Box(3).Size]"));
    }

    [Fact]
    public async Task ANamespacedImportExposesNamesAsMembers()
    {
        harness.Source.Add("/app/Helpers.ctrl", "function Double(x) => x * 2\nconstant answer = 42\nenumeration Mood\n  Happy\n");

        Assert.Equal("[8, 42, Mood.Happy]", await Result("import \"Helpers\" as Kit\nfunction Main() => [Kit.Double(4), Kit.answer, Kit.Mood.Happy]"));
    }

    [Fact]
    public async Task ANamespacedImportDoesNotMergeNames()
    {
        harness.Source.Add("/app/Helpers.ctrl", "function Double(x) => x * 2\n");

        Assert.Equal("ReferenceError", await FailureKind("import \"Helpers\" as Kit\nfunction Main() => Double(1)"));
    }

    [Fact]
    public async Task NamedImportsBindOnlyTheChosenNamesAndMayRenameThem()
    {
        harness.Source.Add("/app/Helpers.ctrl", "function Double(x) => x * 2\nfunction Triple(x) => x * 3\n");

        Assert.Equal("[8, 9]", await Result("import Double, Triple as Thrice from \"Helpers.ctrl\"\nfunction Main() => [Double(4), Thrice(3)]"));
        Assert.Equal("ReferenceError", await FailureKind("import Double from \"Helpers.ctrl\"\nfunction Main() => Triple(1)"));
        Assert.Equal("ReferenceError", await FailureKind("import Triple as Thrice from \"Helpers.ctrl\"\nfunction Main() => Triple(1)"));
    }

    [Fact]
    public async Task ImportingAnUnknownNameFailsTheLoadWithASuggestion()
    {
        harness.Source.Add("/app/Helpers.ctrl", "function Double(x) => x * 2\n");
        harness.Source.Add("/app/Main.ctrl", "import Doble from \"Helpers.ctrl\"\nfunction Main() => 1\n");

        ProgramLoadException exception = await Assert.ThrowsAsync<ProgramLoadException>(async () => await harness.Load("/app/Main.ctrl"));

        Assert.Contains("declares no 'Doble'", exception.Message);
        Assert.Contains("Double", exception.Message);
    }

    [Fact]
    public async Task PrivateItemsCannotBeImported()
    {
        harness.Source.Add("/app/Helpers.ctrl", "private function Hidden() => 1\nprivate constant secretValue = 2\nprivate enumeration Hush\n  Quiet\nprivate record Quiet\n  A: Integer\nfunction Visible() => Hidden() + secretValue\n");

        Assert.Equal("3", await Result("import \"Helpers.ctrl\"\nfunction Main() => Visible()"));
        Assert.Equal("ReferenceError", await FailureKind("import \"Helpers.ctrl\"\nfunction Main() => Hidden()"));
        Assert.Equal("ReferenceError", await FailureKind("import \"Helpers.ctrl\"\nfunction Main() => secretValue"));
        Assert.Equal("ReferenceError", await FailureKind("import \"Helpers.ctrl\"\nfunction Main() => Hush.Quiet"));
        Assert.Equal("TypeError", await FailureKind("import \"Helpers.ctrl\" as Kit\nfunction Main() => Kit.Hidden()"));
    }

    [Fact]
    public async Task ImportingAPrivateNameByNameFailsTheLoad()
    {
        harness.Source.Add("/app/Helpers.ctrl", "private function Hidden() => 1\n");
        harness.Source.Add("/app/Main.ctrl", "import Hidden from \"Helpers.ctrl\"\n");

        ProgramLoadException exception = await Assert.ThrowsAsync<ProgramLoadException>(async () => await harness.Load("/app/Main.ctrl"));

        Assert.Contains("'Hidden' is private", exception.Message);
    }

    [Fact]
    public async Task TheExtensionIsOptionalAndADirectoryResolvesToItsIndex()
    {
        harness.Source.Add("/app/Helpers.ctrl", "constant one = 1\n");
        harness.Source.Add("/app/Pack/Index.ctrl", "constant two = 2\n");
        harness.Source.Add("/app/Pack/Inner.ctrl", "constant three = 3\n");

        Assert.Equal("[1, 2, 3]", await Result("import \"Helpers\"\nimport \"Pack\"\nimport \"Pack/Inner\"\nfunction Main() => [one, two, three]"));
    }

    [Fact]
    public async Task RelativePathsResolveAgainstTheImportingFile()
    {
        harness.Source.Add("/app/Sub/Deep.ctrl", "import \"../Shared.ctrl\"\nfunction FromDeep() => shared + 1\n");
        harness.Source.Add("/app/Shared.ctrl", "constant shared = 10\n");

        Assert.Equal("11", await Result("import \"Sub/Deep.ctrl\"\nfunction Main() => FromDeep()"));
    }

    [Fact]
    public async Task AbsoluteHomeAndLibraryPathsResolve()
    {
        harness.Source.Add("/elsewhere/Abs.ctrl", "constant absolute = 1\n");
        harness.Source.Add("/home/user/Notes/Tilde.ctrl", "constant tilde = 2\n");
        harness.Source.Add("/home/user/.config/ctrl/lib/Common.ctrl", "constant common = 3\n");

        Assert.Equal("[1, 2, 3]", await Result("import \"/elsewhere/Abs.ctrl\"\nimport \"~/Notes/Tilde\"\nimport \"lib:Common\"\nfunction Main() => [absolute, tilde, common]"));
    }

    [Fact]
    public async Task ALibraryImportWithoutALibraryFolderFailsTheLoad()
    {
        harness.Source.Add("/app/Main.ctrl", "import \"lib:Common\"\n");

        ProgramLoadException exception = await Assert.ThrowsAsync<ProgramLoadException>(async () => await harness.Loader.Load("/app/Main.ctrl", new ProgramLoadOptions { Reactive = harness.Reactive }));

        Assert.Contains("library folder", exception.Message);
    }

    [Fact]
    public async Task AMissingImportFailsTheLoadWithTheLocationAndTheCandidates()
    {
        harness.Source.Add("/app/Main.ctrl", "\nimport \"Nope\"\n");

        ProgramLoadException exception = await Assert.ThrowsAsync<ProgramLoadException>(async () => await harness.Load("/app/Main.ctrl"));

        Assert.Contains("/app/Main.ctrl:2:", exception.Message);
        Assert.Contains("/app/Nope.ctrl", exception.Message);
    }

    [Fact]
    public async Task AMissingEntryFileFailsTheLoad()
        => Assert.Contains("/app/Missing.ctrl", (await Assert.ThrowsAsync<ProgramLoadException>(async () => await harness.Load("/app/Missing.ctrl"))).Message);

    [Fact]
    public async Task ImportCyclesAreReportedWithTheCycleListed()
    {
        harness.Source.Add("/app/Main.ctrl", "import \"A\"\n");
        harness.Source.Add("/app/A.ctrl", "import \"B\"\n");
        harness.Source.Add("/app/B.ctrl", "import \"A\"\n");

        ProgramLoadException exception = await Assert.ThrowsAsync<ProgramLoadException>(async () => await harness.Load("/app/Main.ctrl"));

        Assert.Contains("Import cycle: /app/A.ctrl -> /app/B.ctrl -> /app/A.ctrl", exception.Message);
        Assert.Contains("/app/B.ctrl:1:", exception.Message);
    }

    [Fact]
    public async Task AnEntryThatImportsItselfIsACycle()
    {
        harness.Source.Add("/app/Main.ctrl", "import \"Main.ctrl\"\n");

        ProgramLoadException exception = await Assert.ThrowsAsync<ProgramLoadException>(async () => await harness.Load("/app/Main.ctrl"));

        Assert.Contains("Import cycle: /app/Main.ctrl -> /app/Main.ctrl", exception.Message);
    }

    [Fact]
    public async Task AModuleImportedTwiceIsOneInstanceAndRunsOnce()
    {
        harness.Source.Add("/app/Counter.ctrl", "state count = 0\nPrint(\"counter loaded\")\nfunction Bump()\n  count += 1\n  count\n");
        harness.Source.Add("/app/Left.ctrl", "import \"Counter.ctrl\"\nfunction LeftBump() => Bump()\n");
        harness.Source.Add("/app/Right.ctrl", "import \"Counter.ctrl\"\nfunction RightBump() => Bump()\n");

        Assert.Equal("[1, 2]", await Result("import \"Left.ctrl\"\nimport \"Right.ctrl\"\nfunction Main() => [LeftBump(), RightBump()]"));
        Assert.Equal(["counter loaded"], harness.Printed);
        Assert.Equal(1, harness.Source.Reads["/app/Counter.ctrl"]);
    }

    [Fact]
    public async Task EveryModuleIsReadExactlyOnceAndHashedFromTheBytesThatWereParsed()
    {
        byte[] bytes = [.. new byte[] { 0xEF, 0xBB, 0xBF }, .. Encoding.UTF8.GetBytes("constant one = 1\n")];
        harness.Source.AddBytes("/app/Helpers.ctrl", bytes);
        harness.Source.Add("/app/Main.ctrl", "import \"Helpers.ctrl\"\nimport \"Helpers\"\nfunction Main() => one\n");

        IScriptProgram program = await harness.Load("/app/Main.ctrl");

        Assert.Equal(1, harness.Source.Reads["/app/Main.ctrl"]);
        Assert.Equal(1, harness.Source.Reads["/app/Helpers.ctrl"]);
        IScriptModule helpers = program.Modules[0];
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), helpers.Snapshot.Hash);
        Assert.Equal("constant one = 1\n", helpers.Snapshot.Text);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("import \"Helpers.ctrl\"\nimport \"Helpers\"\nfunction Main() => one\n"))).ToLowerInvariant(), program.Entry.Snapshot.Hash);
    }

    [Fact]
    public async Task ModulesAreListedInDependencyOrderWithTheEntryLast()
    {
        harness.Source.Add("/app/A.ctrl", "import \"C\"\n");
        harness.Source.Add("/app/B.ctrl", "import \"C\"\n");
        harness.Source.Add("/app/C.ctrl", "constant leaf = 1\n");
        harness.Source.Add("/app/Main.ctrl", "import \"A\"\nimport \"B\"\n");

        IScriptProgram program = await harness.Load("/app/Main.ctrl");

        Assert.Equal(["/app/C.ctrl", "/app/A.ctrl", "/app/B.ctrl", "/app/Main.ctrl"], program.Modules.Select(module => module.Snapshot.Path));
        Assert.Same(program.Modules[^1], program.Entry);
        Assert.Equal([program.Modules[0]], program.Modules[1].Imports);
    }

    [Fact]
    public async Task ImportsRunDepthFirstBeforeTheImporter()
    {
        harness.Source.Add("/app/A.ctrl", "import \"C\"\nPrint(\"A\")\n");
        harness.Source.Add("/app/B.ctrl", "Print(\"B\")\n");
        harness.Source.Add("/app/C.ctrl", "Print(\"C\")\n");
        harness.Source.Add("/app/Main.ctrl", "Print(\"before\")\nimport \"A\"\nimport \"B\"\nPrint(\"Main\")\n");

        await (await harness.Load("/app/Main.ctrl")).Initialize();

        Assert.Equal(["C", "A", "B", "before", "Main"], harness.Printed);
    }

    [Fact]
    public async Task SyntaxErrorsFailTheLoadWithDiagnosticsAndThePath()
    {
        harness.Source.Add("/app/Broken.ctrl", "function Broken(\n");
        harness.Source.Add("/app/Main.ctrl", "import \"Broken\"\n");

        ProgramLoadException exception = await Assert.ThrowsAsync<ProgramLoadException>(async () => await harness.Load("/app/Main.ctrl"));

        Assert.NotEmpty(exception.Diagnostics);
        Assert.Contains("/app/Broken.ctrl", exception.Message);
        Assert.All(exception.Diagnostics, diagnostic => Assert.Equal("/app/Broken.ctrl", diagnostic.Span.File));
    }

    [Fact]
    public async Task ANameImportedWithoutAnAliasThatCollidesIsAnError()
    {
        harness.Source.Add("/app/One.ctrl", "function Shared() => 1\n");
        harness.Source.Add("/app/Two.ctrl", "function Shared() => 2\n");
        harness.Source.Add("/app/Main.ctrl", "import \"One\"\nimport \"Two\"\n");

        ProgramLoadException exception = await Assert.ThrowsAsync<ProgramLoadException>(async () => await harness.Load("/app/Main.ctrl"));

        Assert.Contains("'Shared' is already declared", exception.Message);
    }

    [Fact]
    public async Task ADeclarationThatCollidesWithAnImportedNameIsAnError()
    {
        harness.Source.Add("/app/One.ctrl", "function Shared() => 1\n");
        harness.Source.Add("/app/Main.ctrl", "import \"One\"\nfunction Shared() => 2\n");

        ProgramLoadException exception = await Assert.ThrowsAsync<ProgramLoadException>(async () => await harness.Load("/app/Main.ctrl"));

        Assert.Contains("'Shared' is already declared", exception.Message);
        Assert.Equal("E0401", exception.Diagnostics[0].Code);
    }

    [Fact]
    public async Task DuplicateTopLevelNamesAreAnError()
    {
        harness.Source.Add("/app/Main.ctrl", "function Thing() => 1\nrecord Thing\n  A: Integer\n");

        ProgramLoadException exception = await Assert.ThrowsAsync<ProgramLoadException>(async () => await harness.Load("/app/Main.ctrl"));

        Assert.Contains("'Thing' is already declared", exception.Message);
        Assert.Contains("/app/Main.ctrl:", exception.Message);
    }

    [Fact]
    public async Task AnAliasThatCollidesWithADeclarationIsAnError()
    {
        harness.Source.Add("/app/One.ctrl", "constant one = 1\n");
        harness.Source.Add("/app/Main.ctrl", "import \"One\" as Kit\nfunction Kit() => 1\n");

        await Assert.ThrowsAsync<ProgramLoadException>(async () => await harness.Load("/app/Main.ctrl"));
    }

    [Fact]
    public async Task ImportedApplicationEntitiesAreIgnored()
    {
        harness.Source.Add("/app/Lib.ctrl", "application\n  Name: \"Library\"\n  Singleton: true\nconstant one = 1\n");
        harness.Source.Add("/app/Main.ctrl", "application\n  Name: \"Real\"\nimport \"Lib.ctrl\"\n");

        IScriptProgram program = await harness.Load("/app/Main.ctrl");
        await program.Initialize();

        Assert.Equal("Real", program.Application!.DisplayName);
        Assert.False(program.Application.Singleton);
    }

    [Fact]
    public async Task ModuleLevelStateBelongsToTheProgramInstance()
    {
        harness.Source.Add("/app/Counter.ctrl", "state count = 0\nfunction Bump()\n  count += 1\n  count\n");
        harness.Source.Add("/app/Main.ctrl", "import \"Counter.ctrl\"\n");
        ScriptHarness other = new(harness.Source);

        IScriptProgram first = await harness.Load("/app/Main.ctrl");
        IScriptProgram second = await other.Load("/app/Main.ctrl");
        await first.Initialize();
        await second.Initialize();
        await ((FunctionValue)first.Entry.Scope.FindLocal("Bump")!.Read()).Callable.Invoke(CallArguments.Empty);
        ScriptValue secondResult = await ((FunctionValue)second.Entry.Scope.FindLocal("Bump")!.Read()).Callable.Invoke(CallArguments.Empty);

        Assert.Equal("1", secondResult.Describe());
    }

    [Fact]
    public async Task TopLevelNamesAreHoistedSoFunctionsRecordsAndEnumerationsWorkBeforeTheirDeclaration()
        => Assert.Equal("[3, \"Box\", Late.One]", await Result("function Main() => [Use(), Box(1).Name, Late.One]\nfunction Use() => Helper()\nfunction Helper() => 3\nrecord Box\n  Size: Integer\n  Name: String = \"Box\"\nenumeration Late\n  One"));

    [Fact]
    public async Task TopLevelInitializersRunInFileOrder()
    {
        harness.Source.Add("/app/Main.ctrl", "constant first = 1\nPrint(\"a {first}\")\nconstant second = first + 1\nPrint(\"b {second}\")\n");

        await (await harness.Load("/app/Main.ctrl")).Initialize();

        Assert.Equal(["a 1", "b 2"], harness.Printed);
    }

    [Fact]
    public async Task ReadingATopLevelValueBeforeItIsInitializedIsAReferenceError()
    {
        harness.Source.Add("/app/Main.ctrl", "constant early = Later()\nfunction Later() => value\nconstant value = 1\n");
        IScriptProgram program = await harness.Load("/app/Main.ctrl");

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await program.Initialize());

        Assert.Equal("ReferenceError", exception.Error.Kind.Name);
        Assert.Contains("'value'", exception.Message);
    }

    [Fact]
    public async Task ReadingAStateBeforeItsDeclarationRunsIsAReferenceError()
    {
        harness.Source.Add("/app/Main.ctrl", "Print(count)\nstate count = 1\n");
        IScriptProgram program = await harness.Load("/app/Main.ctrl");

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await program.Initialize());

        Assert.Equal("ReferenceError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task FunctionsCalledAfterInitializationSeeTopLevelValues()
        => Assert.Equal("6", await Result("constant factor = 3\nfunction Main() => Scale(2)\nfunction Scale(x) => x * factor"));

    [Fact]
    public async Task ATopLevelDestructuringDeclaresEveryName()
        => Assert.Equal("[1, 2, 3]", await Result("constant [a, b] = [1, 2]\nlet Map(c) = Map(c: 3)\nfunction Main() => [a, b, c]"));

    [Fact]
    public async Task ModulesCanBeLoadedAgainWithAFreshInstance()
    {
        harness.Source.Add("/app/Main.ctrl", "let n = 0\nfunction Main()\n  n += 1\n  n\n");

        IScriptProgram first = await harness.Load("/app/Main.ctrl");
        IScriptProgram second = await harness.Load("/app/Main.ctrl");
        await first.Initialize();
        await second.Initialize();
        await first.CallFunction("Main", CallArguments.Empty);

        Assert.Equal("1", (await second.CallFunction("Main", CallArguments.Empty)).Describe());
        Assert.Equal(2, harness.Source.Reads["/app/Main.ctrl"]);
    }

    [Fact]
    public async Task ASymbolicLinkResolvesToTheSameModuleInstance()
    {
        harness.Paths.Setup(paths => paths.ResolveSymbolicLinks("/app/Link.ctrl")).Returns("/app/Real.ctrl");
        harness.Source.Add("/app/Real.ctrl", "constant x = 1\nPrint(\"loaded\")\n");
        harness.Source.Add("/app/Main.ctrl", "import \"Real\"\nimport \"Link\" as Again\n");

        await (await harness.Load("/app/Main.ctrl")).Initialize();

        Assert.Equal(["loaded"], harness.Printed);
    }

    [Fact]
    public async Task TheFileModuleSourceReadsFilesAndDirectories()
    {
        string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string path = Path.Combine(directory, "A.ctrl");
            await File.WriteAllTextAsync(path, "constant a = 1\n");
            FileModuleSource source = new();

            ReadOnlyMemory<byte>? bytes = await source.Read(path);

            Assert.Equal("constant a = 1\n", Encoding.UTF8.GetString(bytes!.Value.Span));
            Assert.Null(await source.Read(Path.Combine(directory, "Missing.ctrl")));
            Assert.Null(await source.Read(directory));
            Assert.True(await source.IsDirectory(directory));
            Assert.False(await source.IsDirectory(path));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task TheImportResolverListsCandidatesInOrder()
    {
        harness.Source.Add("/app/Pack/Index.ctrl", string.Empty);
        ImportResolver resolver = new(harness.Source, harness.Paths.Object);

        Assert.Equal(["/app/Pack.ctrl", "/app/Pack/Index.ctrl"], await resolver.Candidates("Pack", "/app/Main.ctrl", null));
        Assert.Equal(["/app/Other.ctrl"], await resolver.Candidates("Other.ctrl", "/app/Main.ctrl", null));
        Assert.Equal(["/home/user/X.ctrl"], await resolver.Candidates("~/X.ctrl", "/app/Main.ctrl", null));
        Assert.Equal(["/lib/Y.ctrl"], await resolver.Candidates("lib:Y", "/app/Main.ctrl", "/lib"));
        Assert.Equal(["/Z.ctrl"], await resolver.Candidates("../Z", "/app/Main.ctrl", null));
    }

    private async Task<string> FailureKind(string entry)
    {
        harness.Source.Add("/app/Main.ctrl", entry);
        IScriptProgram program = await harness.Load("/app/Main.ctrl");
        await program.Initialize();
        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await program.CallFunction("Main", CallArguments.Empty));
        return exception.Error.Kind.Name;
    }

    [Fact]
    public async Task AssigningATopLevelVariableBeforeItsDeclarationIsAReferenceError()
    {
        harness.Source.Add("/app/Main.ctrl", "early = 5\nlet early = 1\n");
        IScriptProgram program = await harness.Load("/app/Main.ctrl");

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await program.Initialize());

        Assert.Equal("ReferenceError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task TheDefaultFactoryCreatesALoaderThatReadsFromDisk()
    {
        string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "Helper.ctrl"), "function Double(x) => x * 2\n");
            await File.WriteAllTextAsync(Path.Combine(directory, "Main.ctrl"), "import \"Helper\"\nfunction Main() => Double(21)\n");
            IProgramLoader loader = new IProgramLoader.Factory().Create(harness.Registry, harness.Operations, new SystemPathContext());

            IScriptProgram program = await loader.Load(Path.Combine(directory, "Main.ctrl"), harness.Options());
            await program.Initialize();

            Assert.Equal("42", (await program.CallFunction("Main", CallArguments.Empty)).Describe());
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task TheHostCanSupplyItsOwnSecretMask()
    {
        Mock<ISecretMask> mask = new();
        mask.SetupGet(candidate => candidate.Mask).Returns("[hidden]");
        mask.Setup(candidate => candidate.IsSecret(It.IsAny<ScriptValue>())).Returns<ScriptValue>(value => value is IntegerValue);
        harness.Source.Add("/app/Main.ctrl", "function Main() => [Dump(1), Dump(\"a\")]\n");
        IScriptProgram program = await harness.Loader.Load("/app/Main.ctrl", harness.Options() with { SecretMask = mask.Object });
        await program.Initialize();

        Assert.Equal("[\"[hidden]\", \"\\\"a\\\"\"]", (await program.CallFunction("Main", CallArguments.Empty)).Describe());
    }
}
