namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class BuiltinRegistryTests
{
    private readonly CoreFixture fixture = new();

    private BuiltinFunction Define(string signature, Func<BoundArguments, ScriptValue>? body = null)
    {
        BuiltinRegistry registry = new();
        registry.Function("Test", signature, "summary", body ?? (arguments => V.Null));
        return registry.Functions[0];
    }

    [Fact]
    public void NamespacesAreBuiltOnceAndAgainAfterARegistration()
    {
        BuiltinRegistry registry = new();
        registry.Function("Second", "Run()", "summary", _ => V.Null);
        IReadOnlyList<string> namespaces = registry.Namespaces;
        Assert.Same(namespaces, registry.Namespaces);
        registry.Function("First", "Run()", "summary", _ => V.Null);
        Assert.Equal(["First", "Second"], registry.Namespaces);
        registry.Constant("Third", "Value", "summary", V.I(1));
        Assert.Equal(["First", "Second", "Third"], registry.Namespaces);
    }

    [Fact]
    public void SignaturesParseNamesAndDefaults()
    {
        BuiltinFunction function = Define("Format(count, decimals = 1, name = \"a, b\", flag = true, nothing = null, items = [], span = 5Seconds, mode = TimeFormat.Date, ratio = 0.5, size?)");
        Assert.Equal("Format", function.Name);
        Assert.Equal(["count", "decimals", "name", "flag", "nothing", "items", "span", "mode", "ratio", "size"], function.Parameters.Select(parameter => parameter.Name));
        Assert.True(function.Parameters[0].IsRequired);
        V.Eq(V.I(1), function.Parameters[1].Default!);
        V.Eq(V.S("a, b"), function.Parameters[2].Default!);
        V.Eq(V.B(true), function.Parameters[3].Default!);
        V.Eq(V.Null, function.Parameters[4].Default!);
        V.Eq(V.L(), function.Parameters[5].Default!);
        V.Eq(V.Sec(5), function.Parameters[6].Default!);
        Assert.Same(BuiltinEnumerations.TimeFormat.Member("Date"), function.Parameters[7].Default);
        V.Eq(V.F(0.5), function.Parameters[8].Default!);
        Assert.True(function.Parameters[9].IsOptional);
        Assert.False(function.Parameters[9].IsRequired);
    }

    [Fact]
    public void RestAndCollectorParametersAreRecognized()
    {
        BuiltinFunction function = Define("Run(command, ...extra, timeout = 5Seconds)");
        Assert.True(function.Parameters[1].IsRest);
        Assert.True(function.Parameters[2].IsNamedOnly);
        Assert.Equal("Test.Run(command, ...extra, timeout = 5Seconds)", function.Signature);
        BuiltinFunction collector = Define("Map(**entries)");
        Assert.True(collector.AcceptsAnyNamed);
        Assert.False(function.AcceptsAnyNamed);
        Assert.Equal("Test.Map(...entries)", collector.Signature);
        Assert.Equal("Test.Pi()", Define("Pi()").Signature);
        Assert.Empty(Define("Pi").Parameters);
    }

    [Fact]
    public void UnsupportedDefaultsFailAtRegistrationTime()
        => Assert.Throws<InvalidOperationException>(() => Define("Bad(x = Nope.Value)"));

    [Fact]
    public void BindingAppliesDefaultsAndTracksWhatWasProvided()
    {
        BuiltinFunction function = Define("F(a, b = 2, c?)");
        BoundArguments bound = function.Bind(null, CallArguments.Of(V.I(1)));
        V.Eq(V.I(1), bound[0]);
        V.Eq(V.I(2), bound[1]);
        V.Eq(V.Null, bound[2]);
        Assert.True(bound.IsProvided(0));
        Assert.False(bound.IsProvided(1));
        Assert.False(bound.IsProvided(2));
        BoundArguments named = function.Bind(null, new CallArguments { Positional = [V.I(1)], Named = [new("c", V.Null)] });
        Assert.True(named.IsProvided(2));
        BoundArguments positional = function.Bind(null, CallArguments.Of(V.I(1), V.I(5), V.I(6)));
        V.Eq(V.I(5), positional[1]);
    }

    [Fact]
    public void MutableDefaultsAreFreshForEveryCall()
    {
        BuiltinFunction function = Define("F(items = [])");
        ListValue first = (ListValue)function.Bind(null, CallArguments.Empty)[0];
        first.Add(V.I(1));
        V.Eq(V.L(), function.Bind(null, CallArguments.Empty)[0]);
    }

    [Fact]
    public void BindingReportsUnknownDuplicateMissingAndExcessArguments()
    {
        BuiltinFunction function = Define("F(first, second = 2)");
        ScriptException unknown = V.Throws("TypeError", () => function.Bind(null, new CallArguments { Positional = [V.I(1)], Named = [new("secnd", V.I(1))] }));
        Assert.Contains("second", unknown.Message, StringComparison.Ordinal);
        V.Throws("TypeError", () => function.Bind(null, new CallArguments { Positional = [V.I(1), V.I(2)], Named = [new("second", V.I(1))] }));
        ScriptException missing = V.Throws("TypeError", () => function.Bind(null, CallArguments.Empty));
        Assert.Contains("first", missing.Message, StringComparison.Ordinal);
        V.Throws("TypeError", () => function.Bind(null, CallArguments.Of(V.I(1), V.I(2), V.I(3))));
    }

    [Fact]
    public void CallbackArgumentsDropExcessPositionalValues()
    {
        BuiltinFunction function = Define("F(first)");
        V.Eq(V.I(1), function.Bind(null, CallArguments.Callback(V.I(1), V.I(2), V.I(3)))[0]);
    }

    [Fact]
    public void RestParametersCollectTheRemainingPositionalValues()
    {
        BuiltinFunction function = Define("F(first, ...rest, option = 1)");
        BoundArguments bound = function.Bind(null, new CallArguments { Positional = [V.I(1), V.I(2), V.I(3)], Named = [new("option", V.I(9))] });
        V.Eq(V.Ints(2, 3), bound[1]);
        V.Eq(V.I(9), bound[2]);
        V.Eq(V.L(), function.Bind(null, CallArguments.Of(V.I(1)))[1]);
        V.Throws("TypeError", () => function.Bind(null, new CallArguments { Positional = [V.I(1)], Named = [new("rest", V.I(1))] }));
    }

    [Fact]
    public void CollectorsKeepTheExtraNamedArgumentsInOrder()
    {
        BuiltinFunction function = Define("M(**entries)");
        BoundArguments bound = function.Bind(null, new CallArguments { Named = [new("b", V.I(1)), new("a", V.I(2))] });
        Assert.Equal(["b", "a"], bound.ExtraNamed.Select(pair => pair.Key));
    }

    [Fact]
    public void TypedAccessorsNameTheParameterInTheError()
    {
        BuiltinFunction function = Define("F(text, count)");
        BoundArguments bound = function.Bind(null, CallArguments.Of(V.I(1), V.S("x")));
        ScriptException exception = V.Throws("TypeError", () => bound.Text(0));
        Assert.Contains("'text'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Text", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Integer", exception.Message, StringComparison.Ordinal);
        V.Throws("TypeError", () => bound.Integer(1));
        V.Throws("TypeError", () => bound.Number(1));
        V.Throws("TypeError", () => bound.Condition(0));
        V.Throws("TypeError", () => bound.Callable(0));
        V.Throws("TypeError", () => bound.As<ListValue>(0));
        Assert.Equal(1, bound.Integer(0));
        Assert.Equal(1.0, bound.Number(0));
    }

    [Fact]
    public void ReusedArgumentsKeepNothingOfTheCallBefore()
    {
        BuiltinFunction first = Define("F(a, b = 2, c?)");
        BuiltinFunction second = Define("G(a)");
        BoundArguments shared = new(first, null, [], 0, []);

        first.Rebind(shared, V.S("on"), [V.I(1), V.I(5), V.I(6)]);
        V.Eq(V.I(5), shared[1]);
        Assert.True(shared.IsProvided(2));
        shared.Release();

        first.Rebind(shared, null, [V.I(1)]);
        V.Eq(V.I(2), shared[1]);
        V.Eq(V.Null, shared[2]);
        V.Eq(V.Null, shared.Receiver);
        Assert.False(shared.IsProvided(2));
        shared.Release();

        second.Rebind(shared, null, [V.I(9)]);
        Assert.Same(second, shared.Function);
        V.Eq(V.I(9), shared[0]);
    }

    [Fact]
    public void OnlyRegisteredBuiltinsCanBeDeclaredTransient()
    {
        BuiltinRegistry registry = new();
        registry.Function("Test", "F()", "s", _ => V.Null);
        registry.Method("Test", "M()", "s", _ => V.Null);

        registry.TransientFunctions("Test", ["F"]);
        registry.TransientMethods("Test", ["M"]);

        Assert.True(registry.FindFunction("Test", "F")!.IsTransient);
        Assert.True(registry.FindMethod("Test", "M")!.IsTransient);
        Assert.Throws<InvalidOperationException>(() => registry.TransientFunctions("Test", ["M"]));
        Assert.Throws<InvalidOperationException>(() => registry.TransientMethods("Test", ["F"]));
    }

    [Fact]
    public void DuplicateRegistrationsAreRejected()
    {
        BuiltinRegistry registry = new();
        registry.Function("Test", "F()", "s", _ => V.Null);
        Assert.Throws<InvalidOperationException>(() => registry.Function("Test", "F()", "s", _ => V.Null));
        registry.Method("Test", "F()", "s", _ => V.Null);
        registry.Constant("Test", "Pi", "s", V.I(3));
        Assert.Throws<InvalidOperationException>(() => registry.Constant("Test", "Pi", "s", V.I(3)));
        registry.Register(BuiltinEnumerations.Weekday);
        Assert.Throws<InvalidOperationException>(() => registry.Register(BuiltinEnumerations.Weekday));
        registry.Register(BuiltinRecords.TimeParts);
        Assert.Throws<InvalidOperationException>(() => registry.Register(BuiltinRecords.TimeParts));
    }

    [Fact]
    public void FunctionsMethodsAndPropertiesAreFoundInTheirOwnNamespaces()
    {
        Assert.NotNull(fixture.Registry.FindFunction(string.Empty, "Print"));
        Assert.NotNull(fixture.Registry.FindFunction("Math", "Floor"));
        Assert.Null(fixture.Registry.FindFunction("Math", "ToUpperCase"));
        Assert.NotNull(fixture.Registry.FindMethod("Text", "ToUpperCase"));
        Assert.Null(fixture.Registry.FindMethod("Text", "Floor"));
        Assert.NotNull(fixture.Registry.FindProperty("Math", "Pi"));
        Assert.NotNull(fixture.Registry.FindInstanceProperty("Text", "Length"));
        Assert.Null(fixture.Registry.FindProperty("Text", "Length"));
        Assert.NotNull(fixture.Registry.FindEnumeration("ErrorKind"));
        Assert.NotNull(fixture.Registry.FindRecord("UrlParts"));
        Assert.Null(fixture.Registry.FindEnumeration("Nope"));
    }

    [Fact]
    public void NamespacesAndProtectedNamesCoverTheLibrary()
    {
        string[] expectedNamespaces = ["Base64", "Color", "Csv", "Format", "Hash", "Json", "Math", "Path", "RegularExpression", "Time", "Toml", "Url", "Uuid", "Xml", "Yaml"];
        foreach (string name in expectedNamespaces)
        {
            Assert.Contains(name, fixture.Registry.Namespaces);
        }

        Assert.DoesNotContain("Text", fixture.Registry.Namespaces);
        Assert.DoesNotContain("List", fixture.Registry.Namespaces);
        string[] protectedNames = [.. fixture.Registry.ProtectedNames];
        foreach (string name in new[] { "Math", "Print", "Dump", "TypeOf", "Map", "Set", "Range", "Error", "AssertThrows", "Alignment", "ErrorKind", "TimeParts" })
        {
            Assert.Contains(name, protectedNames);
        }
    }

    [Fact]
    public void EveryGlobalOfTheLibraryThatIsPureIsRegistered()
    {
        foreach (string name in new[] { "Print", "Dump", "TypeOf", "ToText", "ToInteger", "ToNumber", "Range", "Map", "Set", "Error", "Assert", "AssertEqual", "AssertThrows", "Retry" })
        {
            Assert.NotNull(fixture.Registry.FindFunction(string.Empty, name));
        }
    }

    [Fact]
    public void EveryEntryFollowsTheNamingRulesAndHasDocumentation()
    {
        Regex pascal = new("^[A-Z][A-Za-z0-9]*$");
        Regex camel = new("^[a-z][A-Za-z0-9]*$");
        foreach (BuiltinFunction function in fixture.Registry.Functions)
        {
            Assert.Matches(pascal, function.Name);
            Assert.False(string.IsNullOrWhiteSpace(function.Summary), function.QualifiedName);
            foreach (BuiltinParameter parameter in function.Parameters)
            {
                Assert.Matches(camel, parameter.Name);
            }
        }

        foreach (BuiltinProperty property in fixture.Registry.Properties)
        {
            Assert.Matches(pascal, property.Name);
            Assert.False(string.IsNullOrWhiteSpace(property.Summary), property.QualifiedName);
        }
    }

    [Fact]
    public void SuggestionsFindNearestMembers()
    {
        Assert.Contains("Floor", fixture.Registry.SuggestMembers("Math", "Floro"));
        Assert.Contains("Pi", fixture.Registry.SuggestMembers("Math", "Pie"));
        Assert.Contains("Print", fixture.Registry.SuggestMembers(string.Empty, "Prnt"));
        Assert.Contains("ToLowerCase", fixture.Registry.SuggestInstanceMembers("Text", "ToLower"));
        Assert.Contains("Length", fixture.Registry.SuggestInstanceMembers("List", "Lenght"));
        Assert.Empty(fixture.Registry.SuggestMembers("Math", "Completelydifferent"));
    }

    [Fact]
    public async Task FunctionsCanBeWrappedAsCallablesForPassingAsValues()
    {
        IScriptCallable upper = fixture.Registry.FindMethod("Text", "ToUpperCase")!.ToCallable(V.S("abc"));
        V.Eq(V.S("ABC"), await upper.Invoke(CallArguments.Empty));
        Assert.Equal("Text.ToUpperCase", upper.Name);
    }

    [Fact]
    public void PermissionsAndSuspensionAreMetadata()
    {
        BuiltinRegistry registry = new();
        registry.Function("Files", "Read(path)", "s", _ => V.Null, "ReadFiles");
        registry.FunctionTask("Files", "Wait()", "s", (_, _) => ValueTask.FromResult(V.Null), true);
        Assert.Equal("ReadFiles", registry.FindFunction("Files", "Read")!.Permission);
        Assert.False(registry.FindFunction("Files", "Read")!.Suspends);
        Assert.True(registry.FindFunction("Files", "Wait")!.Suspends);
        Assert.Null(registry.FindFunction("Files", "Wait")!.Permission);
    }

    [Fact]
    public async Task ClockAbstractionIsUsedForRealSleeping()
    {
        SystemClock clock = new();
        TimeSpan before = clock.Monotonic;
        await clock.Sleep(TimeSpan.FromMilliseconds(20));
        Assert.True(clock.Monotonic - before >= TimeSpan.FromMilliseconds(15));
        Assert.Equal(clock.Now.Offset, clock.TimeZone.GetUtcOffset(clock.Now));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await clock.Sleep(TimeSpan.FromSeconds(5), new CancellationToken(true)));
    }

    [Fact]
    public void SystemPathContextResolvesExistingLinks()
    {
        string root = Path.Combine(Path.GetTempPath(), "ctrl-values-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "real"));
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(root, "link"), Path.Combine(root, "real"));
            SystemPathContext context = new();
            string real = Directory.ResolveLinkTarget(Path.Combine(root, "link"), true)!.FullName;
            Assert.Equal(real, context.ResolveSymbolicLinks(Path.Combine(root, "link")));
            Assert.Equal(Path.Combine(real, "missing", "x"), context.ResolveSymbolicLinks(Path.Combine(root, "link", "missing", "x")));
            Assert.False(string.IsNullOrEmpty(context.HomeDirectory));
            Assert.Equal(Environment.CurrentDirectory, context.WorkingDirectory);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
