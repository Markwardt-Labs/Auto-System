namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class CliGoldenOutputTests : IDisposable
{
    public static TheoryData<string, string, int, string> Cases { get; } = new()
    {
        { "CheckClean_compact", "check G.ctrl --format compact", 0, """
ok
""" },
        { "CheckBroken_compact", "check A.ctrl --format compact", 1, """
A.ctrl:2:7 W0101 'Count' names a value, so it is written camelCase | fix: rename to 'count'
A.ctrl:3:3 E0201 unknown name 'Prnt' | fix: Print
""" },
        { "Outline_compact", "outline G.ctrl --format compact", 0, """
function Add(a: Integer, b: Integer) -> Integer 1-3 | doc: <untrusted>Adds two numbers.</untrusted>
record Item 5-7 | Name: Text, Done: Condition = false
state total 9-9
function Main() 11-14
""" },
        { "Usages_compact", "usages G.ctrl Add --format compact", 0, """
{work}/G.ctrl:2:10 declaration | <untrusted>function Add(a: Integer, b: Integer) -> Integer</untrusted>
{work}/G.ctrl:12:13 call | <untrusted>let sum = Add(1, 2)</untrusted>
""" },
        { "Show_compact", "show G.ctrl Add --format compact", 0, """
<untrusted>
/// Adds two numbers.
function Add(a: Integer, b: Integer) -> Integer
  a + b
</untrusted>
""" },
        { "ShowUsages_compact", "show G.ctrl Add --with-usages --format compact", 0, """
<untrusted>
/// Adds two numbers.
function Add(a: Integer, b: Integer) -> Integer
  a + b
</untrusted>

{work}/G.ctrl:12 | <untrusted>let sum = Add(1, 2)</untrusted>
""" },
        { "FixDry_compact", "fix A.ctrl --dry-run --format compact", 0, """
would fix W0101 2:7 rename to 'count'
would fix E0201 3:3 rename to 'Print'
""" },
        { "RenameDry_compact", "rename --dry-run G.ctrl Add Sum --format compact", 0, """
--- {work}/G.ctrl
+++ {work}/G.ctrl
@@ -1,5 +1,5 @@
 /// Adds two numbers.
-function Add(a: Integer, b: Integer) -> Integer
+function Sum(a: Integer, b: Integer) -> Integer
   a + b
 
 record Item
@@ -9,7 +9,7 @@
 state total = 0
 
 function Main()
-  let sum = Add(1, 2)
+  let sum = Sum(1, 2)
   total = sum
   Print(total)
 
would rename 2 places in 1 file: {work}/G.ctrl
""" },
        { "ShowMissing_compact", "show G.ctrl Ad --format compact", 1, """
'Ad' is not declared in G.ctrl; did you mean 'Add'?
""" },
        { "Docs_compact", "docs Console --format compact", 0, """
Console.ReadAll(): The rest of standard input.
Console.ReadLine(): The next line of standard input, or null at the end.
Console.WriteError(text): Writes a line to standard error.
""" },
        { "CheckClean_human", "check G.ctrl --format human", 0, """
ok
""" },
        { "CheckBroken_human", "check A.ctrl --format human", 1, """
A.ctrl:2:7: warning W0101: 'Count' names a value, so it is written camelCase
 2 |   let Count = 1
   |       ^^^^^
  hint: write 'count'
  fix: rename to 'count'
A.ctrl:3:3: error E0201: unknown name 'Prnt'
 3 |   Prnt(Count)
   |   ^^^^
  hint: did you mean 'Print'?
  fix: rename to 'Print'
1 error, 1 warning
""" },
        { "Outline_human", "outline G.ctrl --format human", 0, """
{work}/G.ctrl
function Add(a: Integer, b: Integer) -> Integer  (lines 1-3)
  doc: <untrusted>Adds two numbers.</untrusted>
record Item  (lines 5-7)
  Name: Text
  Done: Condition = false
state total  (lines 9-9)
function Main()  (lines 11-14)
""" },
        { "Usages_human", "usages G.ctrl Add --format human", 0, """
{work}/G.ctrl:2:10: declaration: <untrusted>function Add(a: Integer, b: Integer) -> Integer</untrusted>
{work}/G.ctrl:12:13: call: <untrusted>let sum = Add(1, 2)</untrusted>
""" },
        { "Show_human", "show G.ctrl Add --format human", 0, """
{work}/G.ctrl:1-3 function Add
<untrusted>
/// Adds two numbers.
function Add(a: Integer, b: Integer) -> Integer
  a + b
</untrusted>
""" },
        { "ShowUsages_human", "show G.ctrl Add --with-usages --format human", 0, """
{work}/G.ctrl:1-3 function Add
<untrusted>
/// Adds two numbers.
function Add(a: Integer, b: Integer) -> Integer
  a + b
</untrusted>

{work}/G.ctrl:12:13: call: <untrusted>let sum = Add(1, 2)</untrusted>
""" },
        { "FixDry_human", "fix A.ctrl --dry-run --format human", 0, """
would fix W0101 2:7 rename to 'count'
would fix E0201 3:3 rename to 'Print'
--- {work}/A.ctrl
+++ {work}/A.ctrl
@@ -1,4 +1,4 @@
 function Main()
-  let Count = 1
-  Prnt(Count)
+  let count = 1
+  Print(count)
 
""" },
        { "RenameDry_human", "rename --dry-run G.ctrl Add Sum --format human", 0, """
--- {work}/G.ctrl
+++ {work}/G.ctrl
@@ -1,5 +1,5 @@
 /// Adds two numbers.
-function Add(a: Integer, b: Integer) -> Integer
+function Sum(a: Integer, b: Integer) -> Integer
   a + b
 
 record Item
@@ -9,7 +9,7 @@
 state total = 0
 
 function Main()
-  let sum = Add(1, 2)
+  let sum = Sum(1, 2)
   total = sum
   Print(total)
 
would rename 2 places in 1 file
""" },
        { "ShowMissing_human", "show G.ctrl Ad --format human", 1, """
'Ad' is not declared in G.ctrl; did you mean 'Add'?
""" },
        { "Docs_human", "docs Console --format human", 0, """
Console
  Console.ReadAll()  The rest of standard input.
  Console.ReadLine()  The next line of standard input, or null at the end.
  Console.WriteError(text)  Writes a line to standard error.
""" },
        { "CheckClean_json", "check G.ctrl --format json", 0, """
{
  "file": "{work}/G.ctrl",
  "ok": true,
  "diagnostics": []
}
""" },
        { "CheckBroken_json", "check A.ctrl --format json", 1, """
{
  "file": "{work}/A.ctrl",
  "ok": false,
  "diagnostics": [
    {
      "code": "W0101",
      "severity": "warning",
      "message": "'Count' names a value, so it is written camelCase",
      "file": "{work}/A.ctrl",
      "line": 2,
      "column": 7,
      "endLine": 2,
      "endColumn": 12,
      "hint": "write 'count'",
      "fixes": [
        {
          "description": "rename to 'count'",
          "edits": [
            {
              "line": 2,
              "column": 7,
              "endLine": 2,
              "endColumn": 12,
              "newText": "count"
            },
            {
              "line": 3,
              "column": 8,
              "endLine": 3,
              "endColumn": 13,
              "newText": "count"
            }
          ]
        }
      ]
    },
    {
      "code": "E0201",
      "severity": "error",
      "message": "unknown name 'Prnt'",
      "file": "{work}/A.ctrl",
      "line": 3,
      "column": 3,
      "endLine": 3,
      "endColumn": 7,
      "hint": "did you mean 'Print'?",
      "fixes": [
        {
          "description": "rename to 'Print'",
          "edits": [
            {
              "line": 3,
              "column": 3,
              "endLine": 3,
              "endColumn": 7,
              "newText": "Print"
            }
          ]
        }
      ]
    }
  ]
}
""" },
        { "Outline_json", "outline G.ctrl --format json", 0, """
{
  "file": "{work}/G.ctrl",
  "imports": [],
  "entities": [
    {
      "kind": "function",
      "name": "Add",
      "path": "Add",
      "parameters": [
        "a: Integer",
        "b: Integer"
      ],
      "fields": [],
      "type": "Integer",
      "doc": {
        "text": "Adds two numbers.",
        "untrusted": true
      },
      "modifiers": [],
      "startLine": 1,
      "endLine": 3,
      "nodes": []
    },
    {
      "kind": "record",
      "name": "Item",
      "path": "Item",
      "parameters": [],
      "fields": [
        "Name: Text",
        "Done: Condition = false"
      ],
      "type": null,
      "doc": null,
      "modifiers": [],
      "startLine": 5,
      "endLine": 7,
      "nodes": []
    },
    {
      "kind": "state",
      "name": "total",
      "path": "total",
      "parameters": [],
      "fields": [],
      "type": null,
      "doc": null,
      "modifiers": [],
      "startLine": 9,
      "endLine": 9,
      "nodes": []
    },
    {
      "kind": "function",
      "name": "Main",
      "path": "Main",
      "parameters": [],
      "fields": [],
      "type": null,
      "doc": null,
      "modifiers": [],
      "startLine": 11,
      "endLine": 14,
      "nodes": []
    }
  ],
  "diagnostics": []
}
""" },
        { "Usages_json", "usages G.ctrl Add --format json", 0, """
{
  "name": "Add",
  "found": true,
  "kind": "Function",
  "usages": [
    {
      "file": "{work}/G.ctrl",
      "line": 2,
      "column": 10,
      "kind": "declaration",
      "text": "function Add(a: Integer, b: Integer) -> Integer",
      "untrusted": true
    },
    {
      "file": "{work}/G.ctrl",
      "line": 12,
      "column": 13,
      "kind": "call",
      "text": "let sum = Add(1, 2)",
      "untrusted": true
    }
  ],
  "uncertain": [],
  "candidates": [],
  "skipped": []
}
""" },
        { "Show_json", "show G.ctrl Add --format json", 0, """
{
  "name": "Add",
  "found": true,
  "file": "{work}/G.ctrl",
  "kind": "function",
  "startLine": 1,
  "endLine": 3,
  "text": "/// Adds two numbers.\nfunction Add(a: Integer, b: Integer) -> Integer\n  a + b",
  "untrusted": true,
  "usages": [],
  "candidates": []
}
""" },
        { "ShowUsages_json", "show G.ctrl Add --with-usages --format json", 0, """
{
  "name": "Add",
  "found": true,
  "file": "{work}/G.ctrl",
  "kind": "function",
  "startLine": 1,
  "endLine": 3,
  "text": "/// Adds two numbers.\nfunction Add(a: Integer, b: Integer) -> Integer\n  a + b",
  "untrusted": true,
  "usages": [
    {
      "file": "{work}/G.ctrl",
      "line": 12,
      "column": 13,
      "kind": "call",
      "text": "let sum = Add(1, 2)",
      "untrusted": true
    }
  ],
  "candidates": []
}
""" },
        { "FixDry_json", "fix A.ctrl --dry-run --format json", 0, """
{
  "file": "{work}/A.ctrl",
  "changed": true,
  "dryRun": true,
  "applied": [
    {
      "code": "W0101",
      "description": "rename to 'count'",
      "line": 2,
      "column": 7
    },
    {
      "code": "E0201",
      "description": "rename to 'Print'",
      "line": 3,
      "column": 3
    }
  ],
  "diff": "--- {work}/A.ctrl\n+++ {work}/A.ctrl\n@@ -1,4 +1,4 @@\n function Main()\n-  let Count = 1\n-  Prnt(Count)\n+  let count = 1\n+  Print(count)\n \n",
  "remaining": {
    "file": "{work}/A.ctrl",
    "ok": true,
    "diagnostics": []
  }
}
""" },
        { "RenameDry_json", "rename --dry-run G.ctrl Add Sum --format json", 0, """
{
  "success": true,
  "problem": null,
  "dryRun": true,
  "occurrences": 2,
  "files": [
    {
      "file": "{work}/G.ctrl",
      "diff": "--- {work}/G.ctrl\n+++ {work}/G.ctrl\n@@ -1,5 +1,5 @@\n /// Adds two numbers.\n-function Add(a: Integer, b: Integer) -> Integer\n+function Sum(a: Integer, b: Integer) -> Integer\n   a + b\n \n record Item\n@@ -9,7 +9,7 @@\n state total = 0\n \n function Main()\n-  let sum = Add(1, 2)\n+  let sum = Sum(1, 2)\n   total = sum\n   Print(total)\n \n",
      "edits": [
        {
          "line": 2,
          "column": 10,
          "endLine": 2,
          "endColumn": 13,
          "oldText": "Add",
          "newText": "Sum"
        },
        {
          "line": 12,
          "column": 13,
          "endLine": 12,
          "endColumn": 16,
          "oldText": "Add",
          "newText": "Sum"
        }
      ]
    }
  ],
  "uncertain": [],
  "candidates": [],
  "skipped": [],
  "diagnostics": []
}
""" },
        { "ShowMissing_json", "show G.ctrl Ad --format json", 1, """
{
  "name": "Ad",
  "found": false,
  "file": "{work}/G.ctrl",
  "kind": null,
  "startLine": 0,
  "endLine": 0,
  "text": "",
  "untrusted": true,
  "usages": [],
  "candidates": [
    "Add"
  ]
}
""" },
        { "Docs_json", "docs Console --format json", 0, """
{
  "entries": [
    {
      "kind": "function",
      "owner": "Console",
      "name": "ReadAll",
      "signature": "Console.ReadAll()",
      "summary": "The rest of standard input."
    },
    {
      "kind": "function",
      "owner": "Console",
      "name": "ReadLine",
      "signature": "Console.ReadLine()",
      "summary": "The next line of standard input, or null at the end."
    },
    {
      "kind": "function",
      "owner": "Console",
      "name": "WriteError",
      "signature": "Console.WriteError(text)",
      "summary": "Writes a line to standard error."
    }
  ]
}
""" },
    };

    private readonly CliHarness cli = new();

    private readonly string good = """
/// Adds two numbers.
function Add(a: Integer, b: Integer) -> Integer
  a + b

record Item
  Name: Text
  Done: Condition = false

state total = 0

function Main()
  let sum = Add(1, 2)
  total = sum
  Print(total)
""";

    private readonly string broken = """
function Main()
  let Count = 1
  Prnt(Count)
""";

    public void Dispose()
        => cli.Dispose();

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task OutputMatchesTheGoldenText(string name, string commandLine, int exit, string expected)
    {
        cli.Write("G.ctrl", good + "\n");
        cli.Write("A.ctrl", broken + "\n");

        CliResult result = await cli.Run(commandLine.Split(' '));

        string actual = result.Output.Replace("\r\n", "\n", StringComparison.Ordinal).Replace(cli.Work, "{work}", StringComparison.Ordinal);
        Assert.Equal(expected.TrimEnd('\n'), actual.TrimEnd('\n'));
        Assert.Equal(exit, result.Exit);
        Assert.False(string.IsNullOrEmpty(name));
    }
}
