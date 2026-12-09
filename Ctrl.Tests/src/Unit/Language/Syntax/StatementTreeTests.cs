namespace Markwardt.ControlScript.Tests;

public sealed class StatementTreeTests
{
    private readonly ParserFixture fixture = new();

    [Theory]
    [InlineData("x = 1", "Assign")]
    [InlineData("x += 1", "AddAssign")]
    [InlineData("x -= 1", "SubtractAssign")]
    [InlineData("x *= 1", "MultiplyAssign")]
    [InlineData("x /= 1", "DivideAssign")]
    [InlineData("x %= 1", "RemainderAssign")]
    [InlineData("x **= 1", "PowerAssign")]
    [InlineData("x ??= 1", "CoalesceAssign")]
    public void AssignmentOperatorsAreDecoded(string text, string expected)
        => Assert.Equal(Enum.Parse<AssignmentOperator>(expected), Assert.IsType<AssignmentSyntax>(Assert.Single(fixture.ParseStatements(text + "\n"))).Operator);

    [Fact]
    public void BlockValueIsABlockExpression()
    {
        VariableDeclarationSyntax declaration = Assert.IsType<VariableDeclarationSyntax>(Assert.Single(fixture.ParseStatements("let x: Integer =\n  a\n  b\n")));

        Assert.False(declaration.IsConstant);
        Assert.Equal("Integer", Assert.IsType<NamedTypeSyntax>(declaration.Type).Name);
        Assert.Equal(2, Assert.IsType<BlockExpressionSyntax>(declaration.Value).Statements.Count);
    }

    [Fact]
    public void DestructuringDeclarationsHoldPatterns()
    {
        VariableDeclarationSyntax list = Assert.IsType<VariableDeclarationSyntax>(fixture.ParseStatements("constant [first, ...rest] = pair\n")[0]);
        VariableDeclarationSyntax map = Assert.IsType<VariableDeclarationSyntax>(fixture.ParseStatements("let Map(x, y: top, ...others) = origin\n")[0]);

        Assert.True(list.IsConstant);
        Assert.IsType<RestPatternSyntax>(Assert.IsType<ListPatternSyntax>(list.Pattern).Items[1]);
        PatternEntrySyntax[] entries = [.. Assert.IsType<MapPatternSyntax>(map.Pattern).Entries];
        Assert.Null(entries[0].Pattern);
        Assert.Equal("top", Assert.IsType<BindingPatternSyntax>(entries[1].Pattern).Name);
        Assert.True(entries[2].IsRest);
    }

    [Fact]
    public void IfStatementKeepsBranchesAndElse()
    {
        IfStatementSyntax block = Assert.IsType<IfStatementSyntax>(Assert.Single(fixture.ParseStatements("if a\n  x()\nelse if b\n  y()\nelse\n  z()\n")));
        IfStatementSyntax inline = Assert.IsType<IfStatementSyntax>(Assert.Single(fixture.ParseStatements("if a then x() else y()\n")));

        Assert.False(block.IsInline);
        Assert.Equal(2, block.Branches.Count);
        Assert.NotNull(block.ElseBody);
        Assert.True(inline.IsInline);
        Assert.True(inline.Branches[0].Body.IsInline);
        Assert.True(inline.ElseBody!.IsInline);
    }

    [Fact]
    public void LoopsAndJumpsHaveTheirNodes()
    {
        IReadOnlyList<StatementSyntax> statements = fixture.ParseStatements("for [name, value] in settings\n  while ok\n    break\n  continue\nreturn\nthrow \"x\"\nreturn 1\n");

        ForStatementSyntax loop = Assert.IsType<ForStatementSyntax>(statements[0]);
        Assert.IsType<ListPatternSyntax>(loop.Pattern);
        Assert.IsType<WhileStatementSyntax>(loop.Body.Statements[0]);
        Assert.IsType<ContinueStatementSyntax>(loop.Body.Statements[1]);
        Assert.Null(Assert.IsType<ReturnStatementSyntax>(statements[1]).Value);
        Assert.IsType<ThrowStatementSyntax>(statements[2]);
        Assert.NotNull(Assert.IsType<ReturnStatementSyntax>(statements[3]).Value);
    }

    [Fact]
    public void TryHasCatchAndFinally()
    {
        TryStatementSyntax statement = Assert.IsType<TryStatementSyntax>(Assert.Single(fixture.ParseStatements("try\n  a()\ncatch failure\n  b()\nfinally\n  c()\n")));

        Assert.Equal("failure", statement.Catch!.VariableName);
        Assert.NotNull(statement.Finally);
    }

    [Fact]
    public void MatchArmsHoldEveryPatternKind()
    {
        MatchStatementSyntax match = Assert.IsType<MatchStatementSyntax>(Assert.Single(fixture.ParseStatements(
            "match value\n  0 => a()\n  -1 => a()\n  1..=9 => a()\n  ..9 => a()\n  \"A\" | \"B\" => a()\n  null => a()\n  [first, ...rest] => a()\n  Map(isDirectory: true, name) => a()\n  TodoItem(Done: true, Description: description) => a()\n  amount if amount < 0 => a()\n  is String | Integer => a()\n  == limit => a()\n  Page.Overview => a()\n  _ =>\n    a()\n    b()\n")));

        PatternSyntax[] patterns = [.. match.Arms.Select(arm => arm.Pattern)];
        Assert.Equal(0, Assert.IsType<IntegerLiteralSyntax>(Assert.IsType<LiteralPatternSyntax>(patterns[0]).Value).Value);
        Assert.Equal(-1, Assert.IsType<IntegerLiteralSyntax>(Assert.IsType<LiteralPatternSyntax>(patterns[1]).Value).Value);
        Assert.True(Assert.IsType<RangePatternSyntax>(patterns[2]).IsInclusive);
        Assert.Null(Assert.IsType<RangePatternSyntax>(patterns[3]).Start);
        Assert.Equal(2, Assert.IsType<AlternativesPatternSyntax>(patterns[4]).Alternatives.Count);
        Assert.IsType<NullLiteralSyntax>(Assert.IsType<LiteralPatternSyntax>(patterns[5]).Value);
        Assert.Equal(2, Assert.IsType<ListPatternSyntax>(patterns[6]).Items.Count);
        Assert.Equal(2, Assert.IsType<MapPatternSyntax>(patterns[7]).Entries.Count);
        Assert.Equal("TodoItem", Assert.IsType<RecordPatternSyntax>(patterns[8]).TypeName);
        Assert.NotNull(match.Arms[9].Guard);
        Assert.IsType<UnionTypeSyntax>(Assert.IsType<TypePatternSyntax>(patterns[10]).Type);
        Assert.IsType<NameExpressionSyntax>(Assert.IsType<EqualityPatternSyntax>(patterns[11]).Value);
        Assert.Equal("Page.Overview", Assert.IsType<MemberPatternSyntax>(patterns[12]).Path);
        Assert.IsType<WildcardPatternSyntax>(patterns[13]);
        Assert.Equal(2, match.Arms[13].Body.Statements.Count);
        Assert.False(match.Arms[13].Body.IsInline);
    }

    [Fact]
    public void SharedStateRecordsItsKey()
    {
        IReadOnlyList<StatementSyntax> statements = fixture.ParseModule(
            "state volume: Integer = 50 shared \"audio/volume\" formerly oldVolume\nstate a = 1 shared \"k\" secret\nstate b = 1 persisted shared \"j\"\n");

        StateDeclarationSyntax shared = Assert.IsType<StateDeclarationSyntax>(statements[0]);
        StateDeclarationSyntax secret = Assert.IsType<StateDeclarationSyntax>(statements[1]);
        StateDeclarationSyntax both = Assert.IsType<StateDeclarationSyntax>(statements[2]);
        Assert.Equal("audio/volume", shared.SharedKey);
        Assert.Equal("oldVolume", shared.FormerName);
        Assert.False(shared.IsPersisted);
        Assert.Equal(("k", true), (secret.SharedKey, secret.IsSecret));
        Assert.Equal(("j", true), (both.SharedKey, both.IsPersisted));
        Assert.Null(Assert.IsType<StateDeclarationSyntax>(fixture.ParseModule("state c = 0\n")[0]).SharedKey);
    }

    [Fact]
    public void StateDeclarationCarriesItsFlags()
    {
        StateDeclarationSyntax state = Assert.IsType<StateDeclarationSyntax>(fixture.ParseModule("state volume: Integer = 50 persisted formerly oldVolume secret\n")[0]);
        StateDeclarationSyntax plain = Assert.IsType<StateDeclarationSyntax>(fixture.ParseModule("state count = 0\n")[0]);

        Assert.True(state.IsPersisted);
        Assert.True(state.IsSecret);
        Assert.Equal("oldVolume", state.FormerName);
        Assert.False(plain.IsPersisted);
        Assert.Null(plain.FormerName);
    }

    [Fact]
    public void FunctionKeepsAnnotationsParametersAndDocumentation()
    {
        FunctionDeclarationSyntax function = Assert.IsType<FunctionDeclarationSyntax>(Assert.Single(fixture.ParseModule(
            "/// Fetches a page.\n/// More detail.\n@Exclusive\n@Debounced(300Milliseconds)\nprivate function Fetch(\n  /// where\n  address: String,\n  timeout: Duration = 5Seconds,\n  ...rest: List<String>) -> Map\n  1\n")));

        Assert.True(function.IsPrivate);
        Assert.Equal("Fetch a page.".Replace("Fetch", "Fetches"), function.Documentation!.Split('\n')[0]);
        Assert.Equal(["Exclusive", "Debounced"], function.Annotations.Select(annotation => annotation.Name));
        Assert.Single(function.Annotations[1].Arguments);
        Assert.Equal(["address", "timeout", "rest"], function.Parameters.Select(parameter => parameter.Name));
        Assert.Equal("where", function.Parameters[0].Documentation);
        Assert.True(function.Parameters[2].IsRest);
        Assert.Equal("Map", Assert.IsType<NamedTypeSyntax>(function.ReturnType).Name);
        Assert.False(function.Body.IsInline);
    }

    [Fact]
    public void InlineBodyIsASingleStatement()
    {
        FunctionDeclarationSyntax function = Assert.IsType<FunctionDeclarationSyntax>(Assert.Single(fixture.ParseModule("function Double(value) => value * 2\n")));

        Assert.True(function.Body.IsInline);
        Assert.IsType<ExpressionStatementSyntax>(Assert.Single(function.Body.Statements));
    }

    [Fact]
    public void ImportsHaveTheirForms()
    {
        IReadOnlyList<StatementSyntax> statements = fixture.ParseModule("import \"A.ctrl\"\nimport \"B\" as Kit\nimport Slugify, Truncate as Shorten from \"C.ctrl\"\n");

        Assert.Equal("A.ctrl", Assert.IsType<ImportSyntax>(statements[0]).Path);
        Assert.Equal("Kit", Assert.IsType<ImportSyntax>(statements[1]).Alias);
        ImportSyntax names = Assert.IsType<ImportSyntax>(statements[2]);
        Assert.Equal(["Slugify", "Truncate"], names.Names.Select(name => name.Name));
        Assert.Equal("Shorten", names.Names[1].Alias);
    }

    [Fact]
    public void AwaitHabitIsReportedWithItsOwnCode()
    {
        ParseResult await = fixture.Parse("let x = await task\n", ParseMode.Statements);
        ParseResult spawn = fixture.Parse("spawn Foo()\n", ParseMode.Statements);

        Diagnostic diagnostic = Assert.Single(await.Diagnostics);
        Assert.Equal("E0415", diagnostic.Code);
        Assert.Contains("`await` is not part of the language; use `task.Wait()`", diagnostic.Message);
        Assert.Contains("Task.Start", Assert.Single(spawn.Diagnostics).Message);
    }

    [Fact]
    public void ParseErrorsKeepThePartialTreeAndContinueAtTheNextTopLevelLine()
    {
        ParseResult result = fixture.Parse("function A() => 1\nx = = 2\nfunction C() => 3\n");

        ModuleSyntax module = Assert.IsType<ModuleSyntax>(result.Tree);
        Assert.Equal(["A", "C"], module.Statements.Cast<FunctionDeclarationSyntax>().Select(function => function.Name));
        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(2, diagnostic.Span.Line);
        Assert.True(result.HasErrors);
    }

    [Fact]
    public void LexicalErrorKeepsTheTreeBeforeItAndSuppressesFollowOnErrors()
    {
        ParseResult result = fixture.Parse("function A() => 1\nfunction B() =>\n  ;\n");

        Assert.Single(((ModuleSyntax)result.Tree).Statements);
        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("E0101", diagnostic.Code);
    }

    [Fact]
    public void DiagnosticsAreSortedByPosition()
    {
        ParseResult result = fixture.Parse("a = )\nb = 1 +\n");

        Assert.Equal(result.Diagnostics.OrderBy(diagnostic => diagnostic.Span.Start.Offset), result.Diagnostics);
    }

    [Fact]
    public void ParseResultOfValidTextHasNoErrors()
    {
        ParseResult result = fixture.Parse("x = 1\n");

        Assert.False(result.HasErrors);
        Assert.Equal(ParseMode.Module, result.Tree.Mode);
        Assert.Equal(1, result.Tree.Span.Line);
    }
}
