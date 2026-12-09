namespace Markwardt.ControlScript.Tests;

public sealed class FunctionTypeAnalysisTests
{
    private readonly LanguageFeatureFixture features = new();

    private readonly string declarations = """
        enumeration Mode
          Fast
          Slow

        record Item
          Name: String

        function Take(action: Function(Item)) => action(Item(Name: "a"))
        function Test(check: Function(String, Integer) -> Boolean) => check("a", 1)
        function Choose(pick: Function() -> Mode) => pick()
        function Maybe(label: (Function(Item) -> String)? = null) => label?.(Item(Name: "a"))
        function Named(item: Item) => item.Name
        function Two(first, second) => first
        """ + "\n";

    [Theory]
    [InlineData("function Main()\n  Take(item => item.Name)\n  Take(() => 1)\n  Take(Named)\n  Take(_.Name)\n")]
    [InlineData("function Main()\n  Take((item: Item) => item.Name)\n  Take(Print)\n  Take(Two(_, 1))\n")]
    [InlineData("function Main()\n  Test((text, count) => text.StartsWith(\"a\") && count > 1)\n  Test(text => true)\n")]
    [InlineData("function Main()\n  Choose(() => .Fast)\n  Maybe(null)\n  Maybe(item => item.Name)\n")]
    [InlineData("function Main(action: Function, other: Function(Item, Item))\n  Take(action)\n  Take(other)\n")]
    [InlineData("function Make() -> Function(Mode) -> Mode\n  mode => if mode == .Fast then .Slow else .Fast\n")]
    [InlineData("function Run(action: Function(Mode, Integer) -> String)\n  Print(action(.Slow, 2).ToUpperCase())\n")]
    [InlineData("function Run(action: Function(Integer))\n  1 |> action\n  1 |> action()\n")]
    [InlineData("function Run(action: Function(Integer, Integer), values: List<Integer>)\n  action(...values)\n")]
    [InlineData("state other = x => x\nfunction Main()\n  let handler = Named\n  handler = Two\n  Print(handler)\n  other = (a, b) => a\n  Print(other)\n")]
    [InlineData("record Job\n  Run: Function(Item) -> String = item => item.Name\n\nfunction Main(job: Job)\n  Print(job.Run(Item(Name: \"a\")))\n")]
    [InlineData("function Rest(...values) => 1\nfunction Optional(first = 1, second = 2) => first\nfunction Main()\n  Take(Rest)\n  Take(Optional)\n")]
    public async Task Values_that_fit_a_function_type_are_accepted(string text)
        => await features.Clean(declarations + text);

    [Theory]
    [InlineData("function Main()\n  Take((first, second) => 1)\n", "requires 2 arguments, but only 1 argument is passed")]
    [InlineData("function Main()\n  Take(Two)\n", "requires 2 arguments")]
    [InlineData("function Main()\n  Choose(Named)\n", "requires 1 argument, but only 0 arguments are passed")]
    [InlineData("function Main()\n  Choose(_.Name)\n", "requires 1 argument")]
    [InlineData("function Main()\n  Take((item: String) => item)\n", "parameter 1 of the function is String, but Item is passed")]
    [InlineData("function Wrong(text: String) => text\nfunction Main()\n  Take(Wrong)\n", "parameter 1 of the function is String")]
    [InlineData("function Rest(...values: String) => 1\nfunction Main()\n  Take(Rest)\n", "parameter 1 of the function is String")]
    [InlineData("function Main()\n  Test((text, count) => count)\n", "the function returns Integer, but Boolean is expected")]
    [InlineData("function Count(item: Item) -> Integer => 1\nfunction Main()\n  Maybe(Count)\n", "the function returns Integer, but String is expected")]
    [InlineData("function Main()\n  Take(5)\n", "found Integer")]
    [InlineData("function Main(action: Function(String))\n  Take(action)\n", "parameter 1 of the function is String")]
    [InlineData("function Run(action: Function(Integer))\n  action(\"a\")\n", "expected Integer, found String for the argument '1'")]
    [InlineData("function Run(action: Function(Integer, String))\n  action(1, 2)\n", "expected String, found Integer for the argument '2'")]
    [InlineData("function Run(action: Function(String))\n  1 |> action()\n", "expected String, found Integer for the piped argument")]
    [InlineData("function Run(action: Function() -> String)\n  let count: Integer = action()\n  Print(count)\n", "expected Integer, found String")]
    [InlineData("state action: Function(Item) = (first, second) => 1\n", "requires 2 arguments")]
    [InlineData("function Main()\n  let action: Function() = Named\n  Print(action)\n", "requires 1 argument")]
    [InlineData("function Main()\n  let action: Function()? = null\n  action = Named\n  Print(action)\n", "requires 1 argument")]
    [InlineData("function Make() -> Function(Item)\n  return Two\n", "requires 2 arguments")]
    [InlineData("function Make() -> Function(Item)\n  Two\n", "requires 2 arguments")]
    [InlineData("record Job\n  Run: Function()\n\nfunction Main()\n  Print(Job(Run: Named))\n", "requires 1 argument")]
    [InlineData("function Main()\n  constant pair = (first, second) => 1\n  Take(pair)\n", "requires 2 arguments")]
    [InlineData("component List2(onPick: Function(Item))\n  Row\n\nwindow W\n  List2((a, b) => 1)\n", "requires 2 arguments")]
    [InlineData("window Pick(onPick: Function(Item)) hidden\n  Row\n\nfunction Main()\n  Pick.Open(Two)\n", "requires 2 arguments")]
    [InlineData("function Main()\n  Take(item => Mode.Fast)\n  Choose(() => \"Fast\")\n", "expected Function() -> Mode")]
    public async Task Values_that_do_not_fit_a_function_type_are_a_type_mismatch(string text, string fragment)
        => await features.Single(declarations + text, "E0301", fragment);

    [Theory]
    [InlineData("function Run(action: Function(Integer))\n  action()\n", "takes 1 argument by its type, but 0 are given")]
    [InlineData("function Run(action: Function())\n  action(1)\n", "takes 0 arguments by its type, but 1 is given")]
    [InlineData("function Run(action: (Function(Integer) -> String)?)\n  action?.(1, 2)\n", "but 2 are given")]
    [InlineData("state action: Function(Integer, Integer) = (a, b) => a\nfunction Run()\n  action(1)\n", "takes 2 arguments")]
    [InlineData("record Job\n  Run: Function()\n\nfunction Main(job: Job)\n  job.Run(1)\n", "takes 0 arguments")]
    [InlineData("component C(onPick: Function(Integer))\n  Button \"a\" => onPick()\n", "takes 1 argument")]
    [InlineData("window E(done: Function(Integer)) hidden\n  Button \"a\" => done(1, 2)\n", "takes 1 argument")]
    public async Task A_call_through_an_annotated_name_with_the_wrong_count_is_reported(string text, string fragment)
        => await features.Single(declarations + text, "E0206", fragment);

    [Theory]
    [InlineData("function Main()\n  Take(item => item.Nmae)\n", "E0205", "'Nmae' is not a field of Item")]
    [InlineData("function Main()\n  Take(_.Nmae)\n", "E0205", "'Nmae' is not a field of Item")]
    [InlineData("function Run(action: Function(Mode))\n  action(.Fsat)\n", "E0204", "did you mean 'Fast'?")]
    [InlineData("function Main()\n  Choose(() => .Fsat)\n", "E0204", "did you mean 'Fast'?")]
    [InlineData("function Make() -> Function() -> Mode\n  () => .Fsat\n", "E0204", "did you mean 'Fast'?")]
    [InlineData("state check: (Function(Item) -> Integer)? = item => item.Nmae.Length\n", "E0205", "Nmae")]
    public async Task Lambda_parameters_and_results_take_the_expected_types(string text, string code, string fragment)
        => await features.Single(declarations + text, code, fragment);

    [Fact]
    public async Task Function_types_may_name_qualified_types()
    {
        await features.Clean(LanguageFeatureFixture.Import + "function Run(action: Function(Kit.Item) -> Kit.Shade)\n  Print(action(Kit.Item(Name: \"a\")) == .Light)\n");
        await features.Single(LanguageFeatureFixture.Import + "function Run(action: Function(Kit.Itme))\n  Print(action)\n", "E0201", "did you mean 'Item'?");
    }

    [Fact]
    public async Task Annotations_are_described_the_way_a_script_writes_them()
        => await features.Single("function Run(label: (Function(Integer) -> String)? = null)\n  let count: Integer = label\n  Print(count)\n", "E0301", "found (Function(Integer) -> String)?");
}
