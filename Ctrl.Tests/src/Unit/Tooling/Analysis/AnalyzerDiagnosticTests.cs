namespace Markwardt.ControlScript.Tests;

public sealed class AnalyzerDiagnosticTests
{
    private readonly ToolingFixture fixture = new();

    private async Task<Diagnostic> Single(string text, string code)
        => Assert.Single(await fixture.Diagnostics(text), diagnostic => diagnostic.Code == code);

    [Theory]
    [InlineData("function Main(name: String)\n  Print(name)\n", "unknown type 'String'", "Text")]
    [InlineData("function Main(flag: Boolean)\n  Print(flag)\n", "unknown type 'Boolean'", "Condition")]
    [InlineData("function Main(ratio: Float)\n  Print(ratio)\n", "unknown type 'Float'", "Number")]
    [InlineData("function Main()\n  Print(ToString(1))\n", "unknown name 'ToString'", "ToText")]
    [InlineData("function Main()\n  Print(ToFloat(\"1\"))\n", "unknown name 'ToFloat'", "ToNumber")]
    public async Task A_renamed_type_or_function_suggests_its_new_name(string text, string message, string replacement)
    {
        Diagnostic diagnostic = await Single(text, "E0201");
        Assert.Equal(message, diagnostic.Message);
        Assert.Equal($"did you mean '{replacement}'?", diagnostic.Hint);
        Assert.Equal(replacement, Assert.Single(Assert.Single(diagnostic.Fixes).Edits).NewText);
    }

    [Fact]
    public async Task An_unknown_property_points_at_its_name_and_suggests_the_nearest()
    {
        Diagnostic diagnostic = await Single("window Main\n  Text \"x\"\n    Colour: #fff\n", "E0204");
        Assert.Equal("unknown property 'Colour' on 'Text'", diagnostic.Message);
        Assert.Equal("did you mean 'Color'?", diagnostic.Hint);
        Assert.Equal((3, 5, 3, 11), (diagnostic.Span.Line, diagnostic.Span.Column, diagnostic.Span.EndLine, diagnostic.Span.EndColumn));
        DiagnosticFix fix = Assert.Single(diagnostic.Fixes);
        Assert.Equal("rename to 'Color'", fix.Description);
        Assert.Equal("Color", Assert.Single(fix.Edits).NewText);
    }

    [Fact]
    public async Task A_shorthand_returned_from_a_function_whose_type_is_not_an_enumeration_is_unresolvable()
    {
        Diagnostic diagnostic = await Single("function Count() -> Integer\n  return .Success\n", "E0413");
        Assert.Equal("'.Success' cannot be resolved: Integer is not an enumeration", diagnostic.Message);
        Assert.Contains("ExitCode.Success", diagnostic.Hint);
        Assert.Equal((2, 10), (diagnostic.Span.Line, diagnostic.Span.Column));
        Assert.DoesNotContain(await fixture.Diagnostics("function Count() -> Integer\n  return .Success\n"), item => item.Code == "E0301");
    }

    [Fact]
    public async Task An_unknown_global_suggests_the_registered_name()
    {
        Diagnostic diagnostic = await Single("function Main()\n  Pritn(1)\n", "E0201");
        Assert.Equal("unknown name 'Pritn'", diagnostic.Message);
        Assert.Contains("Print", diagnostic.Hint);
        Assert.Equal("Print", Assert.Single(Assert.Single(diagnostic.Fixes).Edits).NewText);
    }

    [Fact]
    public async Task An_unknown_namespace_member_suggests_through_the_registry()
    {
        Diagnostic diagnostic = await Single("function Main()\n  Print(Math.Flor(1.5))\n", "E0201");
        Assert.Equal("'Math' has no function or property 'Flor'", diagnostic.Message);
        Assert.Contains("Floor", diagnostic.Hint);
        Assert.Equal("Floor", Assert.Single(Assert.Single(diagnostic.Fixes).Edits).NewText);
    }

    [Fact]
    public async Task An_unknown_name_with_several_candidates_offers_no_automatic_fix()
    {
        Diagnostic diagnostic = await Single("function Main()\n  Print(Math.Rond(1.5))\n", "E0201");
        Assert.NotNull(diagnostic.Hint);
        Assert.True(diagnostic.Fixes.Count <= 1);
    }

    [Fact]
    public async Task An_unknown_string_method_suggests_the_instance_member()
    {
        Diagnostic diagnostic = await Single("function Main(text: Text)\n  Print(text.ToLower())\n", "E0204");
        Assert.Contains("ToLowerCase", diagnostic.Hint);
    }

    [Fact]
    public async Task An_unknown_record_field_is_reported_with_the_nearest_field()
    {
        Diagnostic diagnostic = await Single("record Todo\n  Description: Text\nfunction Main(item: Todo)\n  Print(item.Descripton)\n", "E0205");
        Assert.Equal("'Descripton' is not a field of Todo", diagnostic.Message);
        Assert.Equal("did you mean 'Description'?", diagnostic.Hint);
    }

    [Fact]
    public async Task A_string_for_an_enumeration_offers_the_member()
    {
        Diagnostic diagnostic = await Single("window Main\n  Row\n    Align: \"Center\"\n", "E0301");
        Assert.Equal("expected Alignment, found Text for the property 'Align'", diagnostic.Message);
        Assert.Equal("Alignment.Center", Assert.Single(Assert.Single(diagnostic.Fixes).Edits).NewText);
    }

    [Fact]
    public async Task A_wrong_widget_value_type_is_reported_with_both_types()
    {
        Diagnostic diagnostic = await Single("window Main\n  Text \"x\"\n    FontSize: \"big\"\n", "E0301");
        Assert.Contains("found Text", diagnostic.Message);
    }

    [Fact]
    public async Task A_condition_that_is_a_string_offers_a_presence_test()
    {
        Diagnostic diagnostic = await Single("function Main(name: Text)\n  if name\n    Print(1)\n", "E0302");
        Assert.Equal("a condition must be a Condition or null, but this is Text", diagnostic.Message);
        Assert.Equal("name != null", Assert.Single(Assert.Single(diagnostic.Fixes).Edits).NewText);
    }

    [Fact]
    public async Task A_number_in_a_condition_has_no_automatic_fix_when_it_is_an_expression()
    {
        Diagnostic diagnostic = await Single("function Main(count: Integer)\n  if count + 1\n    Print(1)\n", "E0302");
        Assert.Empty(diagnostic.Fixes);
    }

    [Fact]
    public async Task Mixed_string_and_number_offers_interpolation()
    {
        Diagnostic diagnostic = await Single("function Main(count: Integer)\n  Print(\"Total: \" + count)\n", "E0303");
        Assert.Equal("\"Total: {count}\"", Assert.Single(Assert.Single(diagnostic.Fixes).Edits).NewText);
    }

    [Fact]
    public async Task A_binding_that_calls_a_suspending_function_is_impure()
    {
        Diagnostic diagnostic = await Single("derive text = FileSystem.ReadText(\"a\")\n", "E0304");
        Assert.Contains("suspends", diagnostic.Message);
    }

    [Fact]
    public async Task A_binding_that_starts_a_task_is_impure()
    {
        Diagnostic diagnostic = await Single("derive handle = Task.Start(Print, 1)\n", "E0304");
        Assert.Contains("task", diagnostic.Message);
    }

    [Fact]
    public async Task A_function_that_assigns_state_makes_a_binding_that_calls_it_impure()
    {
        string text = "state count = 0\nfunction Bump()\n  count += 1\n  count\nderive next = Bump()\n";
        Diagnostic diagnostic = await Single(text, "E0304");
        Assert.Contains("assigns the state 'count'", diagnostic.Message);
    }

    [Fact]
    public async Task Impurity_flows_through_calls_between_functions_declared_in_any_order()
    {
        string text = "derive next = Outer()\nfunction Outer()\n  Inner()\nfunction Inner()\n  FileSystem.ReadText(\"a\")\n";
        Assert.Contains("E0304", await fixture.Codes(text));
    }

    [Fact]
    public async Task A_callback_given_to_a_component_may_assign_state()
    {
        string text = "state count = 0\nfunction Bump()\n  count += 1\ncomponent Clicker(onBump: Function)\n  Button \"Bump\"\n    on Click => onBump()\nwindow Main\n  Clicker(onBump: () => Bump())\n";
        Assert.Empty(await fixture.Codes(text));
    }

    [Fact]
    public async Task A_protected_name_is_rejected_and_values_cannot_collide()
    {
        Diagnostic diagnostic = await Single("function Time()\n  1\n", "E0402");
        Assert.Contains("built-in", diagnostic.Message);
        Assert.Empty(await fixture.Codes("function Main()\n  let time = 1\n  Print(time)\n"));
    }

    [Fact]
    public async Task A_wrong_arity_message_lists_the_parameters()
    {
        Diagnostic diagnostic = await Single("function Add(first, second = 1)\n  first\nfunction Main()\n  Add()\n", "E0206");
        Assert.Equal("Add is missing the argument 'first'", diagnostic.Message);
        Assert.Equal("its parameters are first, second = ...", diagnostic.Hint);
    }

    [Fact]
    public async Task An_unknown_named_argument_suggests_the_parameter()
    {
        Diagnostic diagnostic = await Single("function Add(first, second = 1)\n  first\nfunction Main()\n  Add(1, secnd: 2)\n", "E0206");
        Assert.Equal("Add has no parameter 'secnd'", diagnostic.Message);
        Assert.Equal("second", Assert.Single(Assert.Single(diagnostic.Fixes).Edits).NewText);
    }

    [Fact]
    public async Task A_builtin_call_is_checked_against_the_registered_signature()
    {
        IReadOnlyList<Diagnostic> diagnostics = await fixture.Diagnostics("function Main()\n  Print(Math.Clamp(1))\n");
        Assert.Equal(["Math.Clamp is missing the argument 'lowest'", "Math.Clamp is missing the argument 'highest'"], diagnostics.Select(diagnostic => diagnostic.Message));
    }

    [Fact]
    public async Task Rest_parameters_accept_any_number_of_positional_arguments()
        => Assert.Empty(await fixture.Codes("function Report(message, ...details)\n  Print(message, details)\nfunction Main()\n  Report(1)\n  Report(1, 2, 3, 4)\n"));

    [Fact]
    public async Task Parameters_after_a_rest_parameter_can_only_be_named()
    {
        string text = "function Report(...details, flag = false)\n  Print(details, flag)\nfunction Main()\n  Report(1, 2, flag: true)\n";
        Assert.Empty(await fixture.Codes(text));
    }

    [Fact]
    public async Task A_spread_argument_suppresses_missing_argument_errors()
        => Assert.Empty(await fixture.Codes("function Add(first, second)\n  first\nfunction Main(arguments)\n  Add(...arguments)\n"));

    [Fact]
    public async Task A_duplicate_declaration_points_at_the_second_and_names_the_first()
    {
        Diagnostic diagnostic = await Single("function Main()\n  let a = 1\n  let a = 2\n  Print(a)\n", "E0202");
        Assert.Equal(3, diagnostic.Span.Line);
        Assert.Contains("line 2", diagnostic.Message);
    }

    [Fact]
    public async Task A_loop_variable_is_fresh_for_every_loop()
        => Assert.Empty(await fixture.Codes("function Main()\n  for item in [1]\n    Print(item)\n  for item in [2]\n    Print(item)\n"));

    [Fact]
    public async Task A_shadowing_parameter_is_allowed_in_a_nested_scope()
        => Assert.Empty(await fixture.Codes("function Main(value)\n  constant doubled = [1].Select(value => value * 2)\n  Print(doubled)\n"));

    [Fact]
    public async Task A_catch_variable_is_scoped_to_its_block()
        => Assert.Contains("E0201", await fixture.Codes("function Main()\n  try\n    Print(1)\n  catch failure\n    Print(failure)\n  Print(failure)\n"));

    [Fact]
    public async Task A_top_level_value_can_be_used_by_a_function_declared_before_it()
        => Assert.Empty(await fixture.Codes("function Main()\n  Print(limit)\n\nconstant limit = 3\n"));

    [Fact]
    public async Task Casing_warnings_rename_the_declaration_and_every_use()
    {
        Diagnostic diagnostic = await Single("state Count = 0\nderive double = Count * 2\nfunction Main()\n  Count += 1\n", "W0101");
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(3, Assert.Single(diagnostic.Fixes).Edits.Count);
        Assert.All(diagnostic.Fixes[0].Edits, edit => Assert.Equal("count", edit.NewText));
    }

    [Theory]
    [InlineData("function add()\n  1\n", "function")]
    [InlineData("record todo\n  Done: Condition\n", "record")]
    [InlineData("enumeration page\n  Overview\n", "enumeration")]
    [InlineData("enumeration Page\n  overview\n", "enumeration member")]
    [InlineData("record Todo\n  done: Condition\n", "record field")]
    [InlineData("window main\n  Text \"x\"\n", "window")]
    [InlineData("component card\n  Row\n", "component")]
    [InlineData("style primary\n  Padding: 1\n", "style")]
    [InlineData("theme ocean\n  Accent: #fff\n", "theme")]
    [InlineData("timer tick every 1Second => Print(1)\n", "timer")]
    [InlineData("service watcher\n  Print(1)\n", "service")]
    [InlineData("test addsOne\n  Print(1)\n", "test")]
    [InlineData("function Main(Value)\n  Print(Value)\n", "parameter")]
    [InlineData("function Main()\n  let Total = 1\n  Print(Total)\n", "value")]
    [InlineData("function Main()\n  for Item in [1]\n    Print(Item)\n", "loop variable")]
    [InlineData("function Main()\n  try\n    Print(1)\n  catch Failure\n    Print(Failure)\n", "catch variable")]
    [InlineData("function Main()\n  constant f = Value => Value\n  Print(f(1))\n", "lambda parameter")]
    [InlineData("function Main(items)\n  match items\n    [First] => Print(First)\n    _ => Print(1)\n", "pattern binding")]
    [InlineData("derive Double = 1\n", "derived value")]
    public async Task Casing_follows_what_a_name_declares(string text, string what)
    {
        Diagnostic diagnostic = (await fixture.Diagnostics(text)).First(candidate => candidate.Code == "W0101");
        Assert.Contains(what, diagnostic.Message);
    }

    [Theory]
    [InlineData("function Add()\n  1\nrecord Todo\n  Done: Condition\nstate count = 0\nconstant limit = 1\nenumeration Page\n  Overview\nwindow Main\n  Text \"x\"\n")]
    [InlineData("function Main(value, other)\n  for item in [value]\n    Print(item, other)\n")]
    public async Task Correct_casing_is_not_reported(string text)
        => Assert.DoesNotContain("W0101", await fixture.Codes(text));

    [Fact]
    public async Task An_unreachable_statement_is_reported_once()
    {
        IReadOnlyList<Diagnostic> diagnostics = await fixture.Diagnostics("function Main()\n  return 1\n  Print(1)\n  Print(2)\n");
        Assert.Single(diagnostics, diagnostic => diagnostic.Code == "W0403");
    }

    [Theory]
    [InlineData("function Main()\n  while true\n    break\n    Print(1)\n")]
    [InlineData("function Main()\n  for item in [1]\n    continue\n    Print(1)\n")]
    [InlineData("function Main()\n  throw \"x\"\n  Print(1)\n")]
    public async Task Code_after_a_jump_is_unreachable(string text)
        => Assert.Contains("W0403", await fixture.Codes(text));

    [Fact]
    public async Task A_match_over_booleans_is_exhaustive()
        => Assert.Empty(await fixture.Codes("function Name(flag: Condition)\n  match flag\n    true => \"y\"\n    false => \"n\"\n"));

    [Fact]
    public async Task A_guarded_arm_does_not_make_a_match_exhaustive()
        => Assert.Contains("W0404", await fixture.Codes("function Name(flag)\n  match flag\n    value if value == 1 => \"y\"\n"));

    [Fact]
    public async Task A_missing_return_is_reported_for_a_declared_result_type_only()
    {
        Assert.Contains("W0405", await fixture.Codes("function Count() -> Integer\n  let total = 1\n"));
        Assert.Empty(await fixture.Codes("function Count()\n  let total = 1\n"));
        Assert.Empty(await fixture.Codes("function Count() -> Integer?\n  let total = 1\n"));
    }

    [Fact]
    public async Task A_function_whose_every_branch_yields_a_value_is_complete()
        => Assert.Empty(await fixture.Codes("function Pick(flag: Condition) -> Text\n  if flag\n    \"a\"\n  else\n    \"b\"\n"));

    [Fact]
    public async Task Diagnostics_are_sorted_by_position()
    {
        IReadOnlyList<Diagnostic> diagnostics = await fixture.Diagnostics("function Main()\n  Print(second)\n  Print(first)\n");
        Assert.Equal([2, 3], diagnostics.Select(diagnostic => diagnostic.Span.Line));
    }

    [Fact]
    public async Task Syntax_errors_stop_semantic_checking_of_that_file()
    {
        IReadOnlyList<string> codes = await fixture.Codes("function Main() {\n  Print(missing)\n}\n");
        Assert.All(codes, code => Assert.StartsWith("E01", code));
    }
}
