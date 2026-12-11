namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Runs the same scripts compiled to bytecode and interpreted, which must not be told apart: results, output, errors and stack traces.
/// </summary>
public sealed class BytecodeParityTests
{
    private async Task<string> Outcome(string script, bool compiles)
    {
        ScriptHarness harness = new();
        List<FakeItemStream> streams = [];

        // Later gives its argument back after really suspending, and Items() is a stream of three numbers.
        harness.Registry.FunctionTask(string.Empty, "Later(value = null)", "Suspends.", async (arguments, _) =>
        {
            await Task.Yield();
            return arguments[0];
        }, true);
        harness.Registry.Function(string.Empty, "Items()", "A stream.", _ =>
        {
            streams.Add(new FakeItemStream(new IntegerValue(1), new IntegerValue(2), new IntegerValue(3)));
            return streams[^1];
        });
        harness.Source.Add("/app/Main.ctrl", script);
        IScriptProgram program = await harness.Loader.Load("/app/Main.ctrl", harness.Options() with { Compiles = compiles });
        await program.Initialize();
        string outcome;
        try
        {
            outcome = (await program.CallFunction("Main", CallArguments.Of([]))).Describe();
        }
        catch (ScriptException exception)
        {
            outcome = $"{exception.Error.Kind.Name}: {exception.Message}\n{string.Join('\n', exception.Error.StackTrace.Items.Select(item => item.ToText()))}";
        }

        return string.Join('\n', harness.Printed.Prepend(outcome).Append($"closed: {string.Join(',', streams.Select(stream => stream.Closed))}"));
    }

    [Theory]
    [InlineData("function Main()\n  let total = 0\n  for i in 0..100\n    total += i * 7 % 13 - 2\n  total")]
    [InlineData("function Main()\n  let n = 3\n  let x = 2.5\n  [n + x, x + n, n - x, x - n, n * x, x * n, n / x, x / n, n / 2, 7 / 2, x % 2, -x, -n]")]
    [InlineData("function Main()\n  let n = 3\n  let x = 3.0\n  [n < x, n <= x, n > x, n >= x, n == x, x == n, n != x, x < 3.5, 2 < x, 1.5 > 1]")]
    [InlineData("function Main()\n  let nan = Math.NotANumber\n  [nan < 1, nan > 1, nan <= nan, nan >= nan, nan == nan, nan != nan, 1 < nan]")]
    [InlineData("function Main()\n  let zero = 0.0\n  1 / zero")]
    [InlineData("function Main()\n  let zero = 0\n  [1.5 / 2, 4 / 2, 7 % 2.5, 5.5 % -2]")]
    [InlineData("function Main()\n  let big = 4611686018427387904\n  big * 2")]
    [InlineData("function Main()\n  let big = 3037000500\n  [big * 3, big * -3, -big * big]")]
    [InlineData("function Main()\n  let smallest = -9223372036854775807 - 1\n  -smallest")]
    [InlineData("function Main()\n  let items = [10, 20, 30]\n  [items[0], items[2], items[-1], items[-3]]")]
    [InlineData("function Main()\n  let items = [10, 20, 30]\n  items[3]")]
    [InlineData("function Main()\n  let items = [10, 20, 30]\n  items[-4]")]
    [InlineData("function Main()\n  let items = [10, 20, 30]\n  items[1.0]")]
    [InlineData("function Main()\n  let items = [1, 2, 3]\n  items[0] = 5.5\n  items[-1] = true\n  items[1] += 40\n  items")]
    [InlineData("function Main()\n  let items = [1, 2, 3]\n  items[3] = 4")]
    [InlineData("function Main()\n  let large = []\n  for i in 0..3000\n    large.Add(i * 3)\n  [large[2999], large[-1], large[1500] + large[1024]]")]
    [InlineData("function Main()\n  let total = 0\n  for i in 5..=1\n    total += 1\n  for i in 10..0\n    total += 1\n  for i in Range(10, 0, -3)\n    total += i\n  for i in Range(0, 10, 4)\n    total += i\n  total")]
    [InlineData("function Main()\n  let seen = []\n  for i in 0..=3\n    seen.Add(i)\n  for i in Range(3, -1, -1)\n    seen.Add(i)\n  seen")]
    [InlineData("function Main()\n  for i in Range(0, 5, 0)\n    Print(i)")]
    [InlineData("function Main()\n  let total = 0\n  for i in 0..10\n    if i == 4\n      continue\n    if i == 8\n      break\n    total += i\n  total")]
    [InlineData("function Main()\n  let n = 1500\n  let x = 0.5\n  let flag = n > 1000\n  [\"{n} {x} {flag} {n * x} {-n} {n / 3}\", \"{1e21} {1e-7} {Math.NotANumber}\"]")]
    [InlineData("function Main()\n  let n = 5\n  let big = 123456789012\n  [n.ToString(), \"{big}\", \"{n}\" + \"{big}\", TypeOf(n), TypeOf(1.5), TypeOf(n > 3)]")]
    [InlineData("function Scale(factor: Number = 1, offset: Number? = null, label: Text? = null) -> Number\n  factor * 2\nfunction Main()\n  [Scale(3), Scale(2.5), Scale(2, 1), Scale(1, null, \"x\"), TypeOf(Scale(3))]")]
    [InlineData("function Count(limit: Integer?) -> Integer?\n  limit\nfunction Main()\n  [Count(3), Count(null), Count(2000000)]")]
    [InlineData("function Flag(active: Condition) -> Condition => active\nfunction Main()\n  [Flag(true), Flag(false)]")]
    [InlineData("function Flag(active: Condition) -> Condition => active\nfunction Main()\n  Flag(1)")]
    [InlineData("function Ratio(value: Number) -> Number => value\nfunction Main()\n  Ratio(\"half\")")]
    [InlineData("function Half(value: Integer) -> Number => value / 2\nfunction Whole(value: Integer) -> Integer => value / 2\nfunction Main()\n  [Half(3), Whole(4)]")]
    [InlineData("function Main()\n  let f: Number = 2\n  let g: Number? = 3\n  let i: Integer = 4\n  [f, g, i, TypeOf(f), TypeOf(g)]")]
    [InlineData("function Main()\n  let i: Integer = 4\n  i = 2.5")]
    [InlineData("function Main()\n  let flag = 1 < 2\n  let other = !flag\n  [flag && other, flag || other, !other, flag == true, other != flag]")]
    [InlineData("function Fib(n) => if n < 2 then n else Fib(n - 1) + Fib(n - 2)\nfunction Main()\n  Fib(15)")]
    [InlineData("function Main()\n  let value = null\n  [value ?? 1, 2.5 ?? 1, false ?? true, 0 ?? 9]")]
    [InlineData("function Main()\n  let items = [1, 2.5, true, \"x\", null, [1]]\n  let seen = []\n  for item in items\n    seen.Add(TypeOf(item))\n  [seen, items.Length, items[1], items[-1], items[2]]")]
    [InlineData("function Main()\n  let items = [1]\n  let total = 0\n  for item in items\n    total += item\n    if items.Length < 5\n      items.Add(item + 1)\n  [total, items]")]
    [InlineData("function Main()\n  let items = [1, 2, 3, 4]\n  let seen = []\n  for item in items\n    seen.Add(item)\n    if item == 2\n      items.Clear()\n  seen")]
    [InlineData("function Main()\n  let words = [\"a\", \"bb\", \"ccc\"]\n  [words.Length, \"héllo\".Length, \"\".Length, words[1].Length]")]
    [InlineData("function Main()\n  let record = Map(Length: 7)\n  [record.Length, Map().Length]")]
    [InlineData("function Main()\n  let items = []\n  let result = items.Add(1)\n  items.Add(2.5)\n  items.Add([3])\n  [result, items, items.Add(4, 5), items]")]
    [InlineData("function Main()\n  let items = [3, 1, 2]\n  items.Add(items.Length)\n  items[0] = items[1] + items[2]\n  items[-1] += 10\n  [items.Sorted(), items.Sum(), items.Contains(3), items.IndexOf(2.0), items.Maximum()]")]
    [InlineData("function Main()\n  let numbers = []\n  for i in 0..2000\n    numbers.Add(i * 2)\n  let total = 0\n  for n in numbers\n    total += n\n  [total, numbers.Where(n => n % 400 == 0), numbers[1999], numbers == numbers.Clone()]")]
    [InlineData("function Main()\n  let total = 0\n  function Add(n)\n    total += n\n  for i in 0..5\n    Add(i * 1000)\n  total")]
    [InlineData("function Main()\n  let count: Number = 1\n  function Bump()\n    count += 1\n  Bump()\n  Bump()\n  [count, TypeOf(count)]")]
    [InlineData("function Main()\n  let count: Integer = 1\n  function Bump()\n    count += 2.5\n  Bump()")]
    [InlineData("function Main()\n  let ratio = 0.5\n  let read = () => ratio * 3\n  ratio = 2\n  let flag = true\n  let check = () => !flag\n  flag = false\n  [read(), check(), 1 + read()]")]
    [InlineData("function Main()\n  let items = [1, 2, 3]\n  items.Add()")]
    [InlineData("function Main()\n  let items = [1]\n  items.Add(a: 1)")]
    [InlineData("function Main()\n  let items = [1, 2]\n  let first = items.Add\n  first(3)\n  items")]
    [InlineData("function Main()\n  let items = [5, 6]\n  let [a, b] = items\n  [a + b, items.Select(n => n * 2), items.Reversed()]")]
    [InlineData("function Main()\n  [7 % -3, -7 % 3, 7 % -1, 7 / 2, 2 ** 10, 1.5 + 2, -(3), !true, 5 in 0..9, 4 >= 4, \"a\" < \"b\", 1 == 1.0, 2 != 3]")]
    [InlineData("function Main()\n  9223372036854775807 + 1")]
    [InlineData("function Main()\n  -9223372036854775807 - 2")]
    [InlineData("function Main()\n  3000000000 * 4000000000")]
    [InlineData("function Main()\n  let zero = 0\n  5 % zero")]
    [InlineData("function Main()\n  1 + true")]
    [InlineData("function Main()\n  if 1\n    2")]
    [InlineData("function Main()\n  true && 3")]
    [InlineData("function Main()\n  [false && Missing(), true || Missing(), null ?? 4, 3 ?? Missing()]")]
    [InlineData("function Main()\n  let value = 1\n  valeu + 1")]
    [InlineData("function Main()\n  later\n  let later = 1")]
    [InlineData("let shadowed = \"outer\"\nfunction Main()\n  let seen = shadowed\n  let shadowed = \"inner\"\n  [seen, shadowed]")]
    [InlineData("function Main()\n  constant fixed = 1\n  fixed = 2")]
    [InlineData("function Main()\n  constant fixed = 1\n  fixed += 2")]
    [InlineData("function Main()\n  constant fixed = 1\n  fixed ??= 2\n  fixed")]
    [InlineData("function Main()\n  missing = 2")]
    [InlineData("function Main()\n  let twice = 1\n  let twice = 2")]
    [InlineData("function Main()\n  let n: Integer = 1\n  n = \"two\"")]
    [InlineData("function Main()\n  let n: Integer = \"one\"")]
    [InlineData("function Main()\n  let f: Number = 1\n  f += 1\n  [f, TypeOf(f)]")]
    [InlineData("function Half(n: Integer) -> Integer\n  n / 2\nfunction Main()\n  Half(3)")]
    [InlineData("function Take(n: Integer) => n\nfunction Main()\n  Take(\"x\")")]
    [InlineData("function Change(n: Integer)\n  n = \"x\"\nfunction Main()\n  Change(1)")]
    [InlineData("function Bump(n)\n  n += 1\n  n\nfunction Main()\n  let n = 1\n  [Bump(n), n]")]
    [InlineData("function Pair(a, b = a * 2, c = b + 1) => [a, b, c]\nfunction Main()\n  [Pair(1), Pair(1, 5), Pair(1, c: 9), Pair(c: 1, a: 2)]")]
    [InlineData("function Rest(first, ...others, last = 0) => [first, others, last]\nfunction Main()\n  [Rest(1), Rest(1, 2, 3), Rest(1, 2, last: 4), Rest(...[5, 6])]")]
    [InlineData("function One(a) => a\nfunction Main()\n  One(1, 2)")]
    [InlineData("function One(a) => a\nfunction Main()\n  One()")]
    [InlineData("function One(a) => a\nfunction Main()\n  One(b: 1)")]
    [InlineData("function Main()\n  let n = 1\n  n()")]
    [InlineData("function Main()\n  let n = 1\n  n(Missing())")]
    [InlineData("function Main()\n  Math.Nothing(1)")]
    [InlineData("function Main()\n  [1].Nothing()")]
    [InlineData("function Main()\n  [Math.Absolute(-3), Math.Pi > 3, \"a,b\".Split(\",\"), [1, 2, 3].Length]")]
    [InlineData("function Main()\n  let functions = []\n  for i in 0..3\n    functions.Add(() => i)\n  functions.Select(f => f())")]
    [InlineData("function Main()\n  let functions = []\n  let i = 0\n  while i < 3\n    let copy = i\n    functions.Add(() => copy + i)\n    i += 1\n  functions.Select(f => f())")]
    [InlineData("function Main()\n  let count = 0\n  let bump = () => Increase()\n  function Increase()\n    count += 1\n    count\n  [bump(), bump(), count]")]
    [InlineData("function Main()\n  let read = () => later\n  let later = 5\n  read()")]
    [InlineData("function Main()\n  function Even(n) => if n == 0 then true else Odd(n - 1)\n  function Odd(n) => if n == 0 then false else Even(n - 1)\n  [Even(10), Odd(7)]")]
    [InlineData("function Main()\n  let found = []\n  for i in 0..10\n    if i == 2\n      continue\n    if i == 5\n      break\n    found.Add(i)\n  found")]
    [InlineData("function Main()\n  let i = 0\n  let seen = []\n  while true\n    i += 1\n    match i\n      2 => continue\n      4 => break\n      _ => seen.Add(i)\n  seen")]
    [InlineData("function Main()\n  let seen = []\n  for i in 0..6\n    let held = i\n    seen.Add(() => held)\n    try\n      if i == 1\n        continue\n      if i == 3\n        break\n    finally\n      seen.Add(() => -held)\n  seen.Select(f => f())")]
    [InlineData("function Find(items, wanted)\n  for item in items\n    match item\n      == wanted => return \"found {item}\"\n      _ => null\n  \"none\"\nfunction Main()\n  [Find([1, 2, 3], 2), Find([1], 9)]")]
    [InlineData("function First(items)\n  for outer in items\n    for inner in outer\n      try\n        return inner\n      finally\n        Print(\"finally\")\n  null\nfunction Main()\n  First([[7]])")]
    [InlineData("function Main()\n  break")]
    [InlineData("function Main()\n  if true\n    continue")]
    [InlineData("function Main()\n  let x =\n    let y = 2\n    y * 3\n  let z =\n    return x + 1\n  0")]
    [InlineData("function Main()\n  let total = 0\n  for i in 0..5\n    let v =\n      if i == 3\n        break\n      i\n    total += v\n  total")]
    [InlineData("function Fail(n)\n  if n == 0\n    throw \"bottom\"\n  Fail(n - 1)\nfunction Main()\n  Fail(3)")]
    [InlineData("function Inner(list)\n  list[9]\nfunction Outer()\n  Inner([1])\nfunction Main()\n  Outer()")]
    [InlineData("function Inner()\n  let a = 1\n  a.Missing\nfunction Outer() => Inner() + 1\nfunction Main()\n  [1].Select(x => Outer())")]
    [InlineData("function Main()\n  try\n    throw \"oops\"\n  catch error\n    Print(error.Message)\n  finally\n    Print(\"done\")\n  3")]
    [InlineData("function Boom()\n  throw \"inside\"\nfunction Main()\n  try\n    Boom()\n  catch error\n    return error.StackTrace\n  null")]
    [InlineData("function Main()\n  let list = [1, 2]\n  let map = Map(a: 1)\n  list[0] += 10\n  list[1] = 20\n  map[\"b\"] = 2\n  map.c = 3\n  map[\"a\"] ??= 9\n  map.d ??= 4\n  map.a *= 5\n  [list, map]")]
    [InlineData("record Item\n  Name: Text\n  Count: Integer = 1\nfunction Main()\n  let item = Item(\"a\")\n  item.Count += 2\n  [item, Item(Name: \"b\", Count: 5)]")]
    [InlineData("record Item\n  Count: Integer\nfunction Main()\n  let item = Item(1)\n  item.Count = \"x\"")]
    [InlineData("function Main()\n  let list = [1]\n  \"{list} then {list.Add(2)} then {list}\"")]
    [InlineData("function Main()\n  let name = \"x\"\n  [\"a {name} b {1 + 2}\", [name, ...[name], 3], 1..4, 1..=4]")]
    [InlineData("function Main()\n  let text = \"hello\"\n  [text[1], text[1..3], [1, 2, 3][..2], text is Text, text is Integer]")]
    [InlineData("function Main()\n  let nothing = null\n  [nothing?.Length, nothing?.Trim().Length ?? 0, \"ab\"?.Length]")]
    [InlineData("function Main()\n  let x = [1]\n  x = [x]\n  x = x ?? []\n  x")]
    [InlineData("function Main()\n  let x = 5\n  x = true && x > 2\n  let y = 1\n  y = (y == 1) || Missing()\n  [x, y]")]
    [InlineData("function Double(x) => x * 2\nfunction Main()\n  [1, 2, 3] |> _.Select(Double)")]
    [InlineData("function Big(x) => x > 1\nfunction Main()\n  [[1, 2], [3]].Select(_.Where(Big(_)))")]
    [InlineData("function Main()\n  let limit = 2\n  [1, 2, 3].Where(_ > limit)")]
    [InlineData("enumeration Side\n  Left\n  Right\nfunction Pick(flip) -> Side\n  if flip\n    return .Left\n  .Right\nfunction Name(side: Side) => side\nfunction Main()\n  let side: Side = .Left\n  side = .Right\n  [Pick(true), Pick(false), Name(.Left), side == .Right, [Side.Left].Contains(.Left)]")]
    [InlineData("function Main()\n  if true\n    1\n  else\n    2")]
    [InlineData("function Value(n)\n  if n > 0\n    \"positive\"\nfunction Main()\n  [Value(1), Value(0)]")]
    [InlineData("function Loop()\n  for i in 0..2\n    i\nfunction Main()\n  [Loop()]")]
    [InlineData("function Early()\n  return\nfunction Main()\n  [Early()]")]
    [InlineData("function Main()\n  let sum = 0\n  for [a, b] in [[1, 2], [3, 4]]\n    sum += a * b\n  sum")]
    [InlineData("function Main()\n  let [a, b] = [1, 2]\n  a + b")]
    [InlineData("function Main()\n  for i in 5\n    i")]
    [InlineData("function Main()\n  let items = [1, 2]\n  for item in items\n    if items.Length < 5\n      items.Add(item)\n  items")]
    [InlineData("function Main()\n  let total = 0\n  for i in 0..5\n    total += Later(i)\n  total")]
    [InlineData("function Add(a, b) => Later(a) + Later(b)\nfunction Main()\n  [Add(1, 2), [1, 2].Select(x => Add(x, Later(x))), [1, 2].Where(_ > Later(1))]")]
    [InlineData("function Pair(a, b = Later(a + 1)) => [a, b]\nfunction Main()\n  Pair(1)")]
    [InlineData("function Main()\n  let n = 0\n  while Later(n < 3)\n    n += 1\n    try\n      if Later(n == 2)\n        continue\n    finally\n      Print(\"{Later(n)}\")\n  n")]
    [InlineData("function Main()\n  let seen = []\n  for item in Items()\n    seen.Add(Later(item))\n  seen")]
    [InlineData("function Main()\n  for item in Items()\n    if item == 2\n      break\n  for item in Items()\n    if item == 2\n      return Later(item)")]
    [InlineData("function Main()\n  for item in Items()\n    for other in Items()\n      throw \"inside {Later(item)}\"")]
    [InlineData("function Main()\n  for item in Items()\n    match Later(item)\n      2 => return \"two\"\n      _ => Print(\"{item}\")\n  \"none\"")]
    [InlineData("function Down(n)\n  if n == 0\n    Later()\n    return [1][5]\n  Down(n - 1)\nfunction Main()\n  Down(3)")]
    [InlineData("function Main()\n  let value =\n    let a = Later(2)\n    a * Later(3)\n  value")]
    [InlineData("function Main()\n  let list = []\n  list.Add(Later(1))\n  list[Later(0)] += Later(5)\n  \"{Later(list)} {list.Contains(Later(6))}\"")]
    public async Task CompiledAndInterpretedCodeBehaveTheSame(string script)
        => Assert.Equal(await Outcome(script + "\n", false), await Outcome(script + "\n", true));

    [Fact]
    public async Task RunawayRecursionIsAStackErrorEitherWay()
    {
        string script = "function Deep(n) => Deep(n + 1)\nfunction Main()\n  Deep(0)\n";

        Assert.StartsWith("StackError", await Outcome(script, false), StringComparison.Ordinal);
        Assert.StartsWith("StackError: The call depth limit of 10000", await Outcome(script, true), StringComparison.Ordinal);
    }
}
