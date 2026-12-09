namespace Markwardt.ControlScript.Tests;

public sealed class ScriptStatementTests
{
    private readonly ScriptHarness harness = new();

    [Theory]
    [InlineData("let a = 1\na = 2\na", "2")]
    [InlineData("let a = 1\na += 4\na", "5")]
    [InlineData("let a = 10\na -= 4\na", "6")]
    [InlineData("let a = 3\na *= 4\na", "12")]
    [InlineData("let a = 9\na /= 2\na", "4.5")]
    [InlineData("let a = 10\na %= 4\na", "2")]
    [InlineData("let a = 2\na **= 5\na", "32")]
    [InlineData("let a = \"x\"\na += \"y\"\na", "\"xy\"")]
    [InlineData("constant a = 5\na", "5")]
    [InlineData("let a = 1\nlet b = a + 1\nb", "2")]
    [InlineData("let [x, y] = [1, 2]\nx + y", "3")]
    [InlineData("let [x, y, z] = [1, 2]\nz", "null")]
    [InlineData("let [x, ...rest] = [1, 2, 3]\nrest", "[2, 3]")]
    [InlineData("let Map(a, b: second, ...others) = Map(a: 1, b: 2, c: 3)\n[a, second, others]", "[1, 2, Map(c: 3)]")]
    [InlineData("let Map(missing) = Map(a: 1)\nmissing", "null")]
    [InlineData("constant [first, [second, third]] = [1, [2, 3]]\nfirst + second + third", "6")]
    [InlineData("let [_, y] = [1, 2]\ny", "2")]
    public async Task VariablesAndDestructuringWork(string body, string expected)
        => Assert.Equal(expected, await harness.Eval(body));

    [Fact]
    public async Task AConstantCannotBeReassigned()
    {
        ScriptException exception = await harness.Fails("constant a = 1\na = 2");

        Assert.Equal("ReferenceError", exception.Error.Kind.Name);
        Assert.Contains("constant 'a'", exception.Message);
    }

    [Fact]
    public async Task AConstantListCanStillBeMutated()
        => Assert.Equal("[1, 2]", await harness.Eval("constant items = [1]\nitems.Add(2)\nitems"));

    [Fact]
    public async Task ANameCannotBeDeclaredTwiceInOneScope()
        => Assert.Equal("ReferenceError", await harness.FailureKind("let a = 1\nlet a = 2"));

    [Fact]
    public async Task ANestedScopeMayShadowAnOuterName()
        => Assert.Equal("[2, 1]", await harness.Eval("let a = 1\nlet inner = 0\nif true\n  let a = 2\n  inner = a\n[inner, a]"));

    [Fact]
    public async Task BlocksCanAssignEnclosingVariables()
        => Assert.Equal("3", await harness.Eval("let total = 0\nfor i in 0..3\n  total += 1\ntotal"));

    [Fact]
    public async Task AVariableDeclaredInABlockIsNotVisibleOutside()
        => Assert.Equal("ReferenceError", await harness.FailureKind("if true\n  let inner = 1\ninner"));

    [Fact]
    public async Task AssigningAnUnknownNameIsAReferenceError()
        => Assert.Equal("ReferenceError", await harness.FailureKind("missing = 1"));

    [Theory]
    [InlineData("let x =\n  let a = 2\n  a * 3\nx", "6")]
    [InlineData("let x =\n  if true\n    \"yes\"\n  else\n    \"no\"\nx", "\"yes\"")]
    [InlineData("let x =\n  match 2\n    1 => \"one\"\n    2 => \"two\"\nx", "\"two\"")]
    [InlineData("let x =\n  try\n    1 / 0\n  catch failure\n    -1\nx", "-1")]
    [InlineData("let a = 1\na =\n  let b = 5\n  b + 1\na", "6")]
    [InlineData("let x =\n  for i in 0..2\n    i\nx", "null")]
    public async Task BlocksAreValues(string body, string expected)
        => Assert.Equal(expected, await harness.Eval(body));

    [Theory]
    [InlineData("if 1 < 2\n  \"a\"\nelse\n  \"b\"", "\"a\"")]
    [InlineData("if 1 > 2\n  \"a\"\nelse if 2 > 1\n  \"b\"\nelse\n  \"c\"", "\"b\"")]
    [InlineData("if 1 > 2\n  \"a\"\nelse if 2 > 3\n  \"b\"\nelse\n  \"c\"", "\"c\"")]
    [InlineData("if 1 > 2\n  \"a\"", "null")]
    [InlineData("if true then \"x\"", "\"x\"")]
    public async Task IfStatementsYieldTheirBranchValue(string body, string expected)
        => Assert.Equal(expected, await harness.Eval(body));

    [Theory]
    [InlineData("let sum = 0\nfor i in [1, 2, 3]\n  sum += i\nsum", "6")]
    [InlineData("let sum = 0\nfor i in 0..4\n  sum += i\nsum", "6")]
    [InlineData("let sum = 0\nfor i in 0..=4\n  sum += i\nsum", "10")]
    [InlineData("let text = \"\"\nfor c in \"héy\"\n  text += c + \".\"\ntext", "\"h.é.y.\"")]
    [InlineData("let keys = []\nfor [key, value] in Map(a: 1, b: 2)\n  keys.Add(key + ToString(value))\nkeys", "[\"a1\", \"b2\"]")]
    [InlineData("let n = 0\nfor _ in 0..3\n  n += 1\nn", "3")]
    [InlineData("let n = 0\nfor item in Set([1, 2, 2, 3])\n  n += item\nn", "6")]
    [InlineData("let found = null\nfor i in 0..10\n  if i == 4\n    found = i\n    break\nfound", "4")]
    [InlineData("let odds = []\nfor i in 0..6\n  if i % 2 == 0 then continue\n  odds.Add(i)\nodds", "[1, 3, 5]")]
    [InlineData("let n = 1\nwhile n < 20\n  n *= 2\nn", "32")]
    [InlineData("let n = 0\nwhile true\n  n += 1\n  if n == 3\n    break\nn", "3")]
    [InlineData("let n = 0\nlet i = 0\nwhile i < 5\n  i += 1\n  if i == 2 then continue\n  n += i\nn", "13")]
    [InlineData("let total = 0\nfor [a, b] in [[1, 2], [3, 4]]\n  total += a * b\ntotal", "14")]
    [InlineData("let seen = []\nfor Map(name) in [Map(name: \"x\"), Map(name: \"y\")]\n  seen.Add(name)\nseen", "[\"x\", \"y\"]")]
    public async Task LoopsIterateEveryIterableKind(string body, string expected)
        => Assert.Equal(expected, await harness.Eval(body));

    [Fact]
    public async Task AForLoopCreatesAFreshBindingPerIteration()
        => Assert.Equal("[0, 1, 2]", await harness.Eval("let fns = []\nfor i in 0..3\n  fns.Add(() => i)\nfns.Select(f => f())"));

    [Fact]
    public async Task IteratingAListSeesTheLiveList()
        => Assert.Equal("[1, 2, 3, 4]", await harness.Eval("let items = [1, 2]\nfor item in items\n  if item < 3\n    items.Add(item + 2)\nitems"));

    [Fact]
    public async Task IteratingAMapUsesASnapshot()
        => Assert.Equal("2", await harness.Eval("let map = Map(a: 1, b: 2)\nlet n = 0\nfor [key, value] in map\n  map.Set(key + \"x\", 0)\n  n += 1\nn"));

    [Fact]
    public async Task BreakAndContinueApplyToTheNearestLoop()
        => Assert.Equal("[[0, 0], [1, 0], [2, 0]]", await harness.Eval("let pairs = []\nfor a in 0..3\n  for b in 0..3\n    if b == 1 then break\n    pairs.Add([a, b])\npairs"));

    [Fact]
    public async Task IteratingANonIterableIsATypeError()
        => Assert.Equal("TypeError", await harness.FailureKind("for x in 5\n  x"));

    [Fact]
    public async Task ReturnLeavesTheNearestFunction()
        => Assert.Equal("4", await harness.Eval("Find()", "function Find()\n  for i in 0..10\n    if i == 4\n      return i\n  -1"));

    [Fact]
    public async Task ReturnInsideAnExpressionBlockLeavesTheFunction()
        => Assert.Equal("\"early\"", await harness.Eval("Early()", "function Early()\n  let x =\n    if true\n      return \"early\"\n    5\n  \"late\""));

    [Fact]
    public async Task BreakInsideAnExpressionBlockLeavesTheLoop()
        => Assert.Equal("1", await harness.Eval("let n = 0\nfor i in 0..5\n  let value =\n    if i == 1\n      break\n    i\n  n += 1\nn"));

    [Fact]
    public async Task AFunctionWithoutAnExpressionResultReturnsNull()
        => Assert.Equal("null", await harness.Eval("Nothing()", "function Nothing()\n  let a = 1"));

    [Fact]
    public async Task ABareReturnYieldsNull()
        => Assert.Equal("null", await harness.Eval("Bare()", "function Bare()\n  return\n  5"));

    [Fact]
    public async Task BreakOutsideALoopIsAnError()
        => Assert.Equal("ValueError", await harness.FailureKind("break"));

    [Fact]
    public async Task AssignmentToARecordFieldRaisesChanged()
    {
        IScriptProgram program = await harness.LoadText("record Box\n  Value: Integer = 0\nfunction Make() => Box()\nfunction Bump(box)\n  box.Value = 5\n");
        RecordValue box = (RecordValue)await program.CallFunction("Make", CallArguments.Empty);
        int changes = 0;
        box.Changed += _ => changes++;

        await program.CallFunction("Bump", CallArguments.Of(box));

        Assert.Equal(1, changes);
        Assert.Equal("5", box.Get("Value").Describe());
    }

    [Fact]
    public async Task AssignmentToAMapEntryAndListIndexRaiseChanged()
    {
        MapValue map = new();
        ListValue list = ListValue.Of([new IntegerValue(0)]);
        int changes = 0;
        map.Changed += _ => changes++;
        list.Changed += _ => changes++;
        IScriptProgram program = await harness.LoadText("function Fill(map, list)\n  map.key = 1\n  map[\"other\"] = 2\n  list[0] = 9\n  list[0] += 1\n");

        await program.CallFunction("Fill", CallArguments.Of(map, list));

        Assert.Equal(4, changes);
        Assert.Equal("Map(key: 1, other: 2)", map.Describe());
        Assert.Equal("[10]", list.Describe());
    }

    [Fact]
    public async Task CompoundAssignmentOnMembersAndIndexesWorks()
        => Assert.Equal("[5, Map(n: 7)]", await harness.Eval("let list = [1]\nlet map = Map(n: 3)\nlist[0] += 4\nmap.n *= 2\nmap.n += 1\n[list[0], map]"));

    [Fact]
    public async Task NamedFunctionsCanBeDeclaredInsideBlocksAndUsedBeforeTheirDeclaration()
        => Assert.Equal("6", await harness.Eval("let r = Twice(3)\nfunction Twice(x) => x * 2\nr"));

    [Fact]
    public async Task LocalFunctionsCaptureEnclosingVariablesByReference()
        => Assert.Equal("[1, 2, 3]", await harness.Eval("let count = 0\nfunction Next()\n  count += 1\n  count\n[Next(), Next(), Next()]"));

    [Fact]
    public async Task EachStatementOfTheBodyRunsInOrder()
    {
        await harness.Run("Print(\"a\")\nPrint(\"b\")\nPrint(1, 2.5, [1])");

        Assert.Equal(["a", "b", "1 2.5 [1]"], harness.Printed);
    }

    [Fact]
    public async Task AnAnnotationIsCheckedOnLet()
    {
        ScriptException exception = await harness.Fails("let count: Integer = \"x\"");

        Assert.Equal("TypeError", exception.Error.Kind.Name);
        Assert.Contains("'count'", exception.Message);
    }

    [Theory]
    [InlineData("let a: Float = 1\na", "1.0")]
    [InlineData("let a: Integer = 1\na", "1")]
    [InlineData("let a: String? = null\na", "null")]
    [InlineData("let a: Integer | String = \"x\"\na", "\"x\"")]
    [InlineData("let a: List<Integer> = [1, 2]\na", "[1, 2]")]
    [InlineData("let a: Number = 2.5\na", "2.5")]
    public async Task AnnotationsAcceptMatchingValuesAndWidenIntegers(string body, string expected)
        => Assert.Equal(expected, await harness.Eval(body));

    [Theory]
    [InlineData("let a: Integer = 1.5")]
    [InlineData("let a: List<Integer> = [\"x\"]")]
    [InlineData("let a: Map<Integer> = Map(k: \"x\")")]
    [InlineData("let a: String = null")]
    [InlineData("let a: Integer | String = 1.5")]
    public async Task AnnotationsRejectMismatchedValues(string body)
        => Assert.Equal("TypeError", await harness.FailureKind(body));

    [Fact]
    public async Task AssignmentChecksTheDeclaredAnnotation()
        => Assert.Equal("TypeError", await harness.FailureKind("let a: Integer = 1\na = \"x\""));

    [Fact]
    public async Task AssignmentWidensIntegersForFloatAnnotations()
        => Assert.Equal("2.0", await harness.Eval("let a: Float = 1.5\na = 2\na"));
}
