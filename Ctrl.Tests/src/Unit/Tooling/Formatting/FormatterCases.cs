namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Formatter cases: a name, an input text, the canonical text the formatter must produce, and whether it succeeds. A failing format must leave the input untouched.
/// </summary>
public sealed class FormatterCases : IEnumerable<object[]>
{
    private readonly object[][] cases =
    [
        ["trailing-whitespace", "function Add(first, second)   \n  first + second   \n", "function Add(first, second)\n  first + second\n", true],
        ["four-space-indent", "function Greet(name)\n    if name != null\n        Print(\"Hello {name}\")\n    else\n        Print(\"Hi\")\n", "function Greet(name)\n  if name != null\n    Print(\"Hello {name}\")\n  else\n    Print(\"Hi\")\n", true],
        ["blank-lines-collapsed", "let a = 1\n\n\n\nlet b = 2\n", "let a = 1\n\nlet b = 2\n", true],
        ["blank-lines-kept", "let a = 1\n\nlet b = 2\n", "let a = 1\n\nlet b = 2\n", true],
        ["no-final-newline", "let a = 1\n", "let a = 1\n", true],
        ["extra-final-newlines", "let a = 1\n\n\n", "let a = 1\n", true],
        ["line-comment", "// a comment\nlet a = 1 // trailing\n", "// a comment\nlet a = 1 // trailing\n", true],
        ["doc-comment", "/// Adds two numbers.\nfunction Add(first, second) => first + second\n", "/// Adds two numbers.\nfunction Add(first, second) => first + second\n", true],
        ["block-comment", "/* block\n   comment */\nlet a = 1\n", "/* block\n   comment */\nlet a = 1\n", true],
        ["comment-in-block", "function Main()\n  // before\n  Print(1)\n  // after\n", "function Main()\n  // before\n  Print(1)\n  // after\n", true],
        ["comment-between-blocks", "if true\n  Print(1)\n// between\nelse\n  Print(2)\n", "if true\n  Print(1)\n// between\nelse\n  Print(2)\n", true],
        ["inline-body-kept", "function Double(value) => value * 2\n", "function Double(value) => value * 2\n", true],
        ["single-statement-block", "function Double(value)\n  value * 2\n", "function Double(value)\n  value * 2\n", true],
        ["long-call-wrapped", "function Main()\n  Print(\"aaaaaaaaaaaaaaaaaaaa\", \"bbbbbbbbbbbbbbbbbbbbbbbb\", \"cccccccccccccccccccccccc\", \"dddddddddddddddddddddddd\")\n", "function Main()\n  Print(\n    \"aaaaaaaaaaaaaaaaaaaa\",\n    \"bbbbbbbbbbbbbbbbbbbbbbbb\",\n    \"cccccccccccccccccccccccc\",\n    \"dddddddddddddddddddddddd\")\n", true],
        ["chain-wrapped", "function Main(users)\n  constant names = users.Where(user => user.Active).Select(user => user.Name).Sorted().Take(10).Join(\", \").ToUpperCase()\n", "function Main(users)\n  constant names = users\n    .Where(user => user.Active)\n    .Select(user => user.Name)\n    .Sorted()\n    .Take(10)\n    .Join(\", \")\n    .ToUpperCase()\n", true],
        ["chain-already-wrapped", "function Main(users)\n  constant names = users\n    .Where(user => user.Active)\n    .Select(user => user.Name)\n", "function Main(users)\n  constant names = users\n    .Where(user => user.Active)\n    .Select(user => user.Name)\n", true],
        ["parenthesized-lambda", "constant sum = (first, second) => first + second\nconstant double = (value) => value * 2\n", "constant sum = (first, second) => first + second\nconstant double = value => value * 2\n", true],
        ["empty-component-parens", "component Page()\n  Text \"x\"\n", "component Page\n  Text \"x\"\n", true],
        ["window-with-params", "window Editor(filePath: String) hidden\n  Title: \"Editing {filePath}\"\n", "window Editor(filePath: String) hidden\n  Title: \"Editing {filePath}\"\n", true],
        ["node-tree", "window Main\n  Title:    \"Example\"\n  Column\n    Padding:   12\n    Text   \"Hello\"\n    Button \"Save\" =>  Save()\n", "window Main\n  Title: \"Example\"\n  Column\n    Padding: 12\n    Text \"Hello\"\n    Button \"Save\" => Save()\n", true],
        ["state-blocks", "style Primary\n  Background: Theme.Accent\n  Hover\n    Opacity: 0.9\n", "style Primary\n  Background: Theme.Accent\n  Hover\n    Opacity: 0.9\n", true],
        ["match-arms", "function F(value)\n  match value\n    0 => \"Zero\"\n    1..=9 => \"Small\"\n    \"A\" | \"B\" => \"Letter\"\n    amount if amount < 0 => \"Negative\"\n    _ =>\n      Print(\"x\")\n      \"Other\"\n", "function F(value)\n  match value\n    0 => \"Zero\"\n    1..=9 => \"Small\"\n    \"A\" | \"B\" => \"Letter\"\n    amount if amount < 0 => \"Negative\"\n    _ =>\n      Print(\"x\")\n      \"Other\"\n", true],
        ["try-catch-finally", "function F()\n  try\n    Print(1)\n  catch failure\n    Print(failure)\n  finally\n    Print(2)\n", "function F()\n  try\n    Print(1)\n  catch failure\n    Print(failure)\n  finally\n    Print(2)\n", true],
        ["strings", "let a = \"text {1 + 2} more\"\nlet b = r\"C:\\path\\{n}\"\nlet c = \"\"\"\n  multi\n  line {a}\n  \"\"\"\n", "let a = \"text {1 + 2} more\"\nlet b = r\"C:\\path\\{n}\"\nlet c = \"\"\"\n  multi\n  line {a}\n  \"\"\"\n", true],
        ["command-literal", "let a = `git log -n {count}`\n", "let a = `git log -n {count}`\n", true],
        ["operators-spacing", "let a = 1+2*3\nlet b = a**2\nlet c = -a\nlet d = !flag\nlet e = a..b\nlet f = a ?? b\n", "let a = 1 + 2 * 3\nlet b = a ** 2\nlet c = -a\nlet d = !flag\nlet e = a..b\nlet f = a ?? b\n", true],
        ["list-multiline", "let items = [\n  1,\n  2,\n  3]\n", "let items = [\n  1,\n  2,\n  3]\n", true],
        ["list-short", "let items = [  1,2,   3 ]\n", "let items = [1, 2, 3]\n", true],
        ["map-call", "let m = Map( a:1,b: 2 )\n", "let m = Map(a: 1, b: 2)\n", true],
        ["import-forms", "import \"Helpers.ctrl\"\nimport \"Library/Theme\"   as   ThemeKit\nimport FormatSize,ParseSize as Parse from \"Units.ctrl\"\n", "import \"Helpers.ctrl\"\nimport \"Library/Theme\" as ThemeKit\nimport FormatSize, ParseSize as Parse from \"Units.ctrl\"\n", true],
        ["application", "application\n    Name: \"Disk Usage\"\n    Permissions: [Permission.Shell,   Permission.ReadFiles]\n", "application\n  Name: \"Disk Usage\"\n  Permissions: [Permission.Shell, Permission.ReadFiles]\n", true],
        ["enumeration-members", "enumeration Priority\n  Low = 1\n  Normal = 5\n  High = 10\n", "enumeration Priority\n  Low = 1\n  Normal = 5\n  High = 10\n", true],
        ["enumeration-commas", "enumeration Page\n  Overview, Details,\n  Settings\n", "enumeration Page\n  Overview\n  Details\n  Settings\n", true],
        ["record-defs", "record TodoItem\n  Identifier: Integer key\n  Description: String\n  Done: Boolean = false formerly Finished\n", "record TodoItem\n  Identifier: Integer key\n  Description: String\n  Done: Boolean = false formerly Finished\n", true],
        ["annotations", "@Exclusive\nfunction Slow()\n  Print(1)\n", "@Exclusive\nfunction Slow()\n  Print(1)\n", true],
        ["timer-service", "timer Tick every 1Second => now = Time.Now()\nservice Watcher restart 2Seconds\n  Print(1)\n", "timer Tick every 1Second => now = Time.Now()\nservice Watcher restart 2Seconds\n  Print(1)\n", true],
        ["shortcut", "window Main\n  shortcut Key.S with ModifierKey.Control => Save()\n", "window Main\n  shortcut Key.S with ModifierKey.Control => Save()\n", true],
        ["inline-if", "let a = if x then 1 else 2\n", "let a = if x then 1 else 2\n", true],
        ["if-else-chain", "if a\n  1\nelse if b\n  2\nelse\n  3\n", "if a\n  1\nelse if b\n  2\nelse\n  3\n", true],
        ["for-key", "window Main\n  for todo in todos key todo.Identifier\n    Text(todo.Description)\n", "window Main\n  for todo in todos key todo.Identifier\n    Text(todo.Description)\n", true],
        ["trailing-comma-args", "Foo(1, 2,)\n", "Foo(1, 2)\n", true],
        ["crlf", "let a = 1\r\nlet b = 2\r\n", "let a = 1\r\nlet b = 2\r\n", true],
        ["while-loop", "while count < 3\n  count += 1\n", "while count < 3\n  count += 1\n", true],
        ["return-and-throw", "function F()\n  return 1\nfunction G()\n  throw Error(ErrorKind.UserError, \"x\")\n", "function F()\n  return 1\nfunction G()\n  throw Error(ErrorKind.UserError, \"x\")\n", true],
        ["semantic-tab-error", "function F()\n\tPrint(1)\n", "function F()\n\tPrint(1)\n", false],
        ["state-persisted", "state todos: List<TodoItem> = [] persisted formerly items\nstate key = \"x\" shared \"a/b\"\nstate token = \"\" secret\n", "state todos: List<TodoItem> = [] persisted formerly items\nstate key = \"x\" shared \"a/b\"\nstate token = \"\" secret\n", true],
        ["property-twoway", "window Main\n  Input\n    Value   <=>   query\n", "window Main\n  Input\n    Value <=> query\n", true],
        ["nested-lambdas", "let f = value => other => value + other\n", "let f = value => other => value + other\n", true],
        ["shorthand-enum", "window Main\n  Row\n    Align:   .Center\n", "window Main\n  Row\n    Align: .Center\n", true],
        ["deep-nesting", "function A()\n  if x\n    for item in items\n      while true\n        match item\n          1 => Print(1)\n          _ => Print(2)\n", "function A()\n  if x\n    for item in items\n      while true\n        match item\n          1 => Print(1)\n          _ => Print(2)\n", true],
        ["no-final-newline-real", "let a = 1", "let a = 1\n", true],
        ["bom-removed", "﻿let a = 1\n", "let a = 1\n", true],
        ["empty-file", "", "", true],
        ["only-comment", "// nothing here\n", "// nothing here\n", true],
        ["shebang", "#!/usr/bin/env ctrl\nlet a = 1\n", "#!/usr/bin/env ctrl\nlet a = 1\n", true],
        ["blank-after-header-removed", "function F()\n\n  Print(1)\n", "function F()\n  Print(1)\n", true],
        ["tab-in-line-whitespace", "let a =\t1\n", "let a = 1\n", true],
    ];

    /// <inheritdoc />
    public IEnumerator<object[]> GetEnumerator()
        => cases.AsEnumerable().GetEnumerator();

    /// <inheritdoc />
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        => GetEnumerator();
}
