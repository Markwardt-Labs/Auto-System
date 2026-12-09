namespace Markwardt.ControlScript.Tests;

public sealed class RegistryTypeNameTests
{
    private readonly ScriptHarness harness = new();

    [Fact]
    public void SignaturesParseTypedParameters()
    {
        (string name, IReadOnlyList<BuiltinParameter> parameters) = "Run(command, mode: ExecutionMode = ExitCode.Success, keyStyle: KeyStyle = KeyStyle.AsWritten, optional?: Duration, ...items: Level, plain = 5, nullable: String? = null)".ParseSignature();

        Assert.Equal("Run", name);
        Assert.Null(parameters[0].TypeName);
        Assert.Equal("mode", parameters[1].Name);
        Assert.Equal("ExecutionMode", parameters[1].TypeName);
        Assert.Equal("KeyStyle", parameters[2].TypeName);
        Assert.Equal("optional", parameters[3].Name);
        Assert.True(parameters[3].IsOptional);
        Assert.Equal("Duration", parameters[3].TypeName);
        Assert.True(parameters[4].IsRest);
        Assert.Equal("Level", parameters[4].TypeName);
        Assert.Equal("plain", parameters[5].Name);
        Assert.Null(parameters[5].TypeName);
        Assert.Equal("String?", parameters[6].TypeName);
        Assert.Equal("nullable", parameters[6].Name);
    }

    [Fact]
    public void UntypedSignaturesKeepWorkingExactlyAsBefore()
    {
        (_, IReadOnlyList<BuiltinParameter> parameters) = "Run(command, ...extra, timeout = 5Seconds, flag?)".ParseSignature();

        Assert.All(parameters, parameter => Assert.Null(parameter.TypeName));
        Assert.True(parameters[1].IsRest);
        Assert.True(parameters[2].IsNamedOnly);
        Assert.Equal("5Seconds", parameters[2].Default!.Describe());
        Assert.True(parameters[3].IsOptional);
        Assert.Equal("Run", "Run(command, ...extra, timeout = 5Seconds, flag?)".ParseSignature().Name);
    }

    [Fact]
    public void SignaturesPrintTheirTypes()
    {
        BuiltinFunction function = new()
        {
            Owner = "Json",
            Name = "Serialize",
            Parameters = "Serialize(value, keyStyle: KeyStyle = KeyStyle.AsWritten, only?: Level, ...rest: Level)".ParseSignature().Parameters,
            Implementation = (_, _) => ValueTask.FromResult<ScriptValue>(NullValue.Instance),
        };

        Assert.Equal("Json.Serialize(value, keyStyle: KeyStyle = KeyStyle.AsWritten, only?: Level, ...rest: Level)", function.Signature);
        Assert.Equal("a: Integer = 5", new BuiltinParameter { Name = "a", TypeName = "Integer", Default = new IntegerValue(5) }.ToSignature());
    }

    [Fact]
    public void TheRegisteredEnumerationParametersCarryTheirTypes()
    {
        Assert.Equal("KeyStyle", harness.Registry.FindFunction("Json", "Serialize")!.Parameters[2].TypeName);
        Assert.Equal("KeyStyle", harness.Registry.FindFunction("Yaml", "Serialize")!.Parameters[1].TypeName);
        Assert.Equal("KeyStyle", harness.Registry.FindFunction("Toml", "Serialize")!.Parameters[1].TypeName);
        Assert.Equal("KeyStyle", harness.Registry.FindMethod("Record", "ToMap")!.Parameters[0].TypeName);
        Assert.Equal("HashAlgorithm", harness.Registry.FindFunction("Hash", "Compute")!.Parameters[1].TypeName);
        Assert.Equal("TimeFormat", harness.Registry.FindFunction("Time", "Format")!.Parameters[1].TypeName);
        Assert.Equal("TimeFormat", harness.Registry.FindFunction("Time", "Parse")!.Parameters[1].TypeName);
        Assert.Null(harness.Registry.FindFunction(string.Empty, "Exit")!.Parameters[0].TypeName);
    }

    [Theory]
    [InlineData("KeyStyle", "KeyStyle")]
    [InlineData("Integer", "Integer")]
    [InlineData("Integer?", "Integer?")]
    [InlineData("List<Permission>", "List<Permission>")]
    [InlineData("Map<Float>", "Map<Float>")]
    [InlineData("Duration | Integer", "Duration | Integer")]
    [InlineData("Window", "Window")]
    [InlineData("RegularExpressionMatch", "RegularExpressionMatch")]
    [InlineData("Any", "Any")]
    public void BuiltInTypeNamesResolve(string text, string expected)
        => Assert.Equal(expected, new TypeResolver(harness.Registry).ResolveBuiltin(text)!.Describe());

    [Theory]
    [InlineData("NoSuchType")]
    [InlineData("List<NoSuchType>")]
    [InlineData("Integer | NoSuchType")]
    [InlineData("NoSuchType?")]
    public void UnknownBuiltInTypeNamesResolveToNull(string text)
        => Assert.Null(new TypeResolver(harness.Registry).ResolveBuiltin(text));

    [Fact]
    public async Task AnEnumerationDefaultImpliesTheParameterTypeWhenNoTypeIsGiven()
    {
        harness.Registry.Function("Test", "Pick(level = Weekday.Monday)", "Picks.", arguments => arguments[0]);

        Assert.Equal("Weekday.Friday", await harness.Eval("Test.Pick(.Friday)"));
    }

    [Fact]
    public async Task ARegisteredTypeNameResolvesShorthandsForPositionalRestAndListParameters()
    {
        harness.Registry.Function("Test", "Perm(first: Permission, ...others: Permission)", "Permissions.", arguments => ListValue.Of([arguments[0], .. arguments.As<ListValue>(1).Items]));
        harness.Registry.Function("Test", "Perms(values: List<Permission>)", "Permissions.", arguments => arguments[0]);

        Assert.Equal("[Permission.Shell, Permission.Network]", await harness.Eval("Test.Perm(.Shell, .Network)"));
        Assert.Equal("[Permission.Shell]", await harness.Eval("Test.Perms([.Shell])"));
    }

    [Fact]
    public async Task UntypedBuiltInParametersCannotResolveShorthands()
    {
        harness.Registry.Function("Test", "Plain(value)", "Plain.", arguments => arguments[0]);

        Assert.Equal("ValueError", await harness.FailureKind("Test.Plain(.Shell)"));
    }
}
