# Language

Control Script is the language of `.ctrl` files. A file defines entities (windows, components, functions, timers, services, trays, styles, themes, enumerations, records, tests) and ordinary statements. A single runtime loads files into isolated instances, lays out and renders their windows, and runs their code.

The design goals, in priority order: small and regular enough that a person or an agent can write a correct script on the first try; every mistake reported with a precise location and a suggested fix; edits visible immediately through hot reload; no hidden concurrency hazards.

## Principles

- **Indentation is the structure.** Blocks are defined by indentation. There are no braces around blocks, no semicolons, and no closing keywords.
- **Dynamically typed with optional annotations.** Values carry their type at run time. Annotations are checked at run time at annotated boundaries and statically where the analyzer can prove a mismatch.
- **Expression oriented.** Conditionals, `match` and `try` produce values. Assignments are statements.
- **Declarative entities plus imperative functions.** The shape of a UI is declared as nodes bound to reactive state. Behavior is written as functions and event handlers.
- **Reactive.** Reading `state` inside a binding records a dependency. Writing it updates exactly what depends on it.
- **Cooperative concurrency.** Code in one instance never runs in parallel with other code in the same instance. Interleaving happens only at suspension points.
- **One canonical form.** There is exactly one way to write most things, and `ctrl fmt` produces it.
- **No magic strings.** A choice between fixed options is an enumeration member (`Alignment.Center`), never a string. The analyzer rejects a string where an enumeration is expected and suggests the member.
- **Inference over ceremony.** What the analyzer can work out is not written: enumeration types (`Align: .Center`), node names, default events (`Button "Add" => Add()`), list keys, state types and single-argument lambdas (`items.Where(!_.Done)`). The analyzer resolves each shorthand and reports a wrong guess with the candidates, and the qualified long form always works, so brevity does not cost accuracy.
- **Verifiable by its author.** A script can be checked without running it, inspected while running (live node tree, state, screenshots), driven with synthetic input, and covered by `test` entities, so a person or an agent can confirm that a change did what it was meant to.
- **Typed data where it matters.** `record` declarations give data a checked shape, so a misspelled field is reported before the script runs.
- **Reach into the machine.** The language is meant for glue: shell commands, files, HTTP, databases, common data formats, D-Bus, desktop windows, input, notifications and other applications' interfaces are all built in, with failures reported as ordinary errors.

## Naming

- **Casing follows what a name is, as in C#.** PascalCase names what the language, the library and the script declare at the level of types and members: entities (`window`, `component`, `style`, `theme`, `timer`, `service`, `tray` and `test` names), records and enumerations with their fields and members, functions, namespaces, widgets, properties, events, methods and node names (`TodoItem`, `MainWindow`, `Add`, `FontSize`, `Theme.Accent`, `Justification.SpaceBetween`, `AddButton`). camelCase names the values a script binds: `let`, `constant`, `state` and `derive` names, the parameters of functions, components, windows, handlers and templates, loop variables, pattern bindings, lambda parameters, the `catch` variable, and the named arguments of calls, which are parameter names (`todoCount`, `draft`, `file`, `timeout: 5Seconds`). The global values are camelCase too: `arguments`, `thisWindow`, and `event` inside a default-event statement.
- **The two can never collide.** A value `path` and the namespace `Path` are different names, and `todo.Done` (a field of a value) reads differently from `Page.Overview` (a member of a type), so the protected-names machinery only has to guard top-level PascalCase declarations.
- **Two exceptions that follow the thing being named.** Building a record uses its field names, which are PascalCase (`TodoItem(Identifier: 1, Description: text)`), and `Map(...)` keys are data, which may have any spelling and are camelCase by convention (`Map(mount, size)` uses the variables' names).
- **Nothing is abbreviated.** Names spell their words out: `function`, `arguments`, `Length`, `Minimum`, `Process`, `FileSystem`, `UserInterface`, `Milliseconds`. Single letters are used only for coordinates (`X`, `Y`) and for the `Key` members that name letters.
- **Acronyms count as words.** They are written `Json`, `Url`, `Utf` (and `json` in a value name), never all capitals.
- **Keywords and literals are lowercase, and so are no values except by coincidence of spelling.** A value cannot be named with a reserved word (`function`, `from`, `in`, `is`, `on`, `as`, `if`, `for`, ...), so built-in parameters are named around them (`action`, `source`, `destination`). The wildcard is `_`.
- The analyzer reports a declared name whose casing does not fit what it declares as warning `W0101`, with the corrected spelling as the fix. It cannot detect abbreviations, so spelling names out is the author's responsibility.
- The names of files, the `ctrl` command line, and keys inside external JSON data are outside the language and follow their own conventions. A command-line option is made from a parameter name by hyphenating its words (`dryRun` becomes `--dry-run`).

## Source files

- UTF-8 text, LF or CRLF line endings. A leading byte order mark is ignored.
- Extension `.ctrl`.
- An optional first line starting with `#!` is ignored, so a script can start with `#!/usr/bin/env ctrl`.
- A file is a module. Its top-level names are visible to the rest of the file regardless of order, and to importers unless marked `private`.

## Lexical structure

### Comments

```
// line comment
/* block comment, /* nesting is allowed */ */
/// doc comment, attaches to the item that follows
```

Doc comments (`///`) on entities, functions and parameters are surfaced by tooling: `ctrl docs`, `ctrl ps --json` and the instance listing show them as descriptions.

### Indentation and blocks

Structure comes from indentation, as in Python, with no punctuation to open or close a block.

- **A block is the lines indented deeper than the line that opens it.** Every line of a block has the same indentation. The block ends at the first following line with less indentation.
- **Spaces only.** A tab in indentation is error `E0102`. Any consistent width works, and the formatter uses two spaces.
- **Blank lines and comment-only lines are ignored** for indentation, so they can sit anywhere.
- **Wrong indentation is an error.** A line indented deeper than the previous line, when that line does not open a block, is `E0103`. A line that dedents to a level no enclosing block uses is `E0104`. A brace or semicolon where a block or the end of a statement is expected is `E0101`.
- **A newline ends a statement.** There are no semicolons.
- **One statement per line,** except that a line may continue (below).

Constructs that take a block put it on the lines below. Nothing follows the opener on its line except what the construct itself defines:

```
function Greet(name)
  Print("Hello {name}")

if ready
  Start()
else
  Wait()

window MainWindow
  Title: "Example"
```

`else`, `else if`, `catch` and `finally` start a line at the same indentation as the `if` or `try` they belong to.

**Inline bodies.** A body that is a single statement can stay on the opener's line:

| Construct | Inline form |
| --- | --- |
| `function`, `on`, `effect`, `timer`, `service`, `shortcut`, `test`, `match` arm | `=> Statement` |
| conditional | `if Condition then Statement` and `if Condition then Value else Value` |
| lambda | `Parameter => Expression` |

```
function Double(value) => value * 2
on Click => count += 1
effect => Log.Information("Count is {count}")
Label = if done then "Finished" else "Pending"
```

An inline body is a single statement with no nested block. If the body needs more than one line, use the block form. In a header (`every`, `after`, `restart`, `with`, a `match` pattern or its guard) an expression ends at the first `=>`, so a lambda written in those positions must be parenthesized.

**Block values.** A line that ends with `=` (in `let`, `constant`, `state`, `derive` or an assignment) takes the following indented block as its value. The block's value is its last expression:

```
let description =
  if remaining == 0
    "Everything is done"
  else if remaining == 1
    "One task left"
  else
    "{remaining} tasks left"
```

A function's value works the same way: its last statement is its result. `if`, `match` and `try` yield a value when they are the last statement of a block. They cannot be nested inside a larger expression on one line; use the `=` block form to assign their value.

**Continuation.** A statement continues onto the next line when:

- a bracket is open. Indentation is ignored inside every bracket. Inside the brackets of a call, an argument list, a list literal or a parameter list, a newline separates elements just as a comma does. Inside a parenthesized group `( expr )` and an index `[ ... ]` newlines are ignored;
- the line ends with a binary operator other than a comparison (`<`, `<=`, `>`, `>=`), or with `,`, `.`, `?.`, `|` or `:`, or, inside brackets, with the `=>` of a lambda. A comparison that must break after its operator is parenthesized, which also means a `>` closing a type argument list never continues a line;
- the next line starts with `.`, `?.`, `|>`, `&&`, `||`, or `??`, however deeply it is indented:

```
names = users
  .Where(user => user.Active)
  .Select(user => user.Name)
  .Sorted()
```

### Identifiers and keywords

Identifiers match `[A-Za-z_][A-Za-z0-9_]*` and are case sensitive.

Reserved words, never usable as names:

```
let constant state derive effect function return if then else for in while
break continue match try catch finally throw import from as private true false
null is on
```

`_` is the wildcard in patterns and in `for` (`for _ in 0..3`), and binds nothing.

Contextual words, special only where noted and otherwise ordinary identifiers: `application window component enumeration record style theme timer service tray test slot hidden every after paused persisted shared formerly secret restart extends key item cell shortcut with`. Contextual words are lowercase, so they can never collide with a PascalCase name. The style state blocks `Hover`, `Pressed`, `Focused`, `Disabled` and `Selected` are the only PascalCase contextual names: alone on a line inside a node they open a state block, while `Selected: ...` is a property.

### Literals

| Kind | Forms |
| --- | --- |
| Integer | `42`, `1_000`, `0xFF`, `0b1010` |
| Number | `3.14`, `1e3`, `2.5e-3` |
| Condition, null | `true`, `false`, `null` |
| Text | `"text"`, with escapes and interpolation |
| Raw string | `r"C:\path\{not interpolated}"`, no escapes, no interpolation, cannot contain `"` |
| Multi-line string | `"""` ... `"""`, `r"""` ... `"""` for raw |
| Color | `#rgb`, `#rgba`, `#rrggbb`, `#rrggbbaa` (hexadecimal digits, either case) |
| Duration | a number directly followed by a unit: `250Milliseconds`, `1.5Seconds`, `2Minutes`, `1Hour`, `3Days` |
| Percent | `50%` |
| List | `[1, 2, 3]` |
| Map | `Map(name: "a", count: 2)`, `Map()` |
| Command | `` `git log -n {count}` `` |

A `%` directly after a number, with no space, is a percent literal, so a remainder is written `10 % 3`. A number followed by `..` is an integer, so `1..10` is a range.

Duration units, singular or plural: `Millisecond(s)`, `Second(s)`, `Minute(s)`, `Hour(s)`, `Day(s)`. `1Second` and `1Seconds` are the same value.

**Text escapes:** `\n \r \t \0 \\ \" \{ \} \u{1F600}`. Any other escape is an error.

**Interpolation:** `{Expression}` inside a string evaluates the expression and converts it with `ToText`. A literal brace is written `\{`. An interpolated expression may be any expression, including string literals and further interpolation (`"{name ?? "Unknown"}"`). Interpolation is the only place braces appear in the language.

**Multi-line strings:** the rest of the opening line after `"""` must be empty, the newline after it is dropped, and the closing `"""` must be the first non-blank text on its line. The indentation of the closing `"""` line is removed from every line. Escapes and interpolation apply. The lines of a multi-line string are text, so they do not take part in block indentation, and a line indented less than the closing delimiter is an error. A newline or a comment inside an `{...}` interpolation is an error, and a lone `}` in string text is written `\}`.

**Maps** are built by calling `Map` with named arguments: `Map(identifier: 1, description: "text")`. Keys are the argument names, written as identifiers in any case, and camelCase by convention. A map with keys that are not identifiers is built by calling `Set` on it (`result.Set("two words", 2)`) or by index assignment (`result["two words"] = 2`), which is the same thing. Spread works as in calls: `Map(...defaults, name: value)`. In a `Map(...)` call a bare name is shorthand for the entry of the same name, so `Map(mount, size)` is `Map(mount: mount, size: size)`, and any other positional expression is an error. Bare names and named entries may appear in any order, so `Map(job: job.Name, attempts)` is valid. This is the one call where a bare name may follow a named entry. Maps are always string keyed.

**Command literals** produce a `Command` value. Each interpolated value is quoted for POSIX `sh` (strings and numbers become one quoted word, a list becomes several quoted words, `null` is an error). `{!Expression}` interpolates raw, unquoted text. Inside a command literal the escapes are `\`` , `\\`, `\{` and `\}`. Commands are consumed by the `Process` functions.

## Types

Type names are PascalCase and are used in annotations and returned by `TypeOf`.

| Type | Notes |
| --- | --- |
| `Null` | The absence of a value. |
| `Condition` | `true` or `false`. |
| `Integer` | 64-bit signed. Overflow throws `ArithmeticError`. |
| `Number` | 64-bit IEEE 754. |
| `Text` | Immutable UTF-8 text. `Length` counts Unicode scalar values; indexing yields one-scalar strings. |
| `Color` | 8-bit RGBA. |
| `Duration` | A length of time with nanosecond resolution. |
| `Percent` | A ratio written `50%`. It is a length when used for a size. In arithmetic it acts as its ratio: `200 * 50%` is `100`, `10% + 5%` is `15%`, percents compare with each other, and `ToNumber(50%)` is `0.5`. |
| `List` | Ordered, mutable, reference semantics. |
| `Map` | Insertion-ordered, mutable, string keys, reference semantics. |
| `Bytes` | Immutable sequence of bytes. `Length`, indexing yields integers from 0 to 255, `ToText()`, `ToBase64()`. A string converts with `ToBytes()`. |
| `Set` | Unordered distinct values with membership tests. `Set(items)` creates one. |
| `Range` | `A..B` (end exclusive) and `A..=B` (end inclusive). Iterable. |
| `Function` | A callable: named function, lambda, or built-in. |
| `Command` | A shell command produced by a command literal. |
| `Error` | Has `Kind` (an enumeration member), `Message`, `Data`, `StackTrace`. |
| enumerations | Each `enumeration` declaration is a type named after it, and its members are the only values of that type. |
| records | Each `record` declaration is a type named after it, with named and checked fields. |
| handles | `Window`, `Node`, `Instance`, `Process`, `Task`, `Timer`, `Canvas`, `Stream`, `Command`, `Database`, `Hotkey`, `AccessibleElement`, `DbusProxy`, `NodeSet`. Created by the runtime, compared by identity. |
| built-in records | The records returned by the library (`ProcessResult`, `HttpResponse`, `DirectoryEntry`, `FileFilter`, `Point`, `DesktopWindow`, ...) are types usable in annotations and patterns. |

`TypeOf(value)` returns the type name as a string, for example `"Integer"`. Tests are written with `is` (`value is Integer`), never by comparing names.

### Annotations

Annotations are optional on `let`, `constant`, `state`, parameters, and return types:

```
let count: Integer = 0
function Area(width: Number, height: Number = 1) -> Number
  width * height
state selected: Text? = null
state tags: List<Text> = []
```

Leave annotations out wherever the type can be inferred: `state count = 0` and `constant page = Page.Overview` need none. They are needed where the initializer says too little (`[]`, `null`, `Map()`), on record fields, and on parameters whose type the analyzer cannot see from their uses. Annotation forms: `Integer Number Text Condition Color Duration Percent List List<T> Map Map<T> Function Any`, a function type (below), an enumeration, record or handle name, `T?` for nullable, `T | U` for a union, and parentheses for grouping. `Map<T>` constrains values. An `Integer` is accepted wherever `Number` is annotated (a parameter, a binding, a record field, a return) and is converted to a `Number`; write `Integer | Number` to accept either without converting. A violated annotation throws `TypeError` at the point of assignment, binding, or return.

**Function types** say how a callback is called: `Function(Item)`, `Function(Text, Integer) -> Condition`, `Function() -> Text?`. Plain `Function` accepts any function.

```
component ItemList(items: List<Item>, onPick: Function(Item), label: (Function(Item) -> Text)? = null)
```

- The parameter types are what a caller of the callback passes, and `->` gives what it returns. Without `->` the result is not constrained. A `?` or `|` after `->` belongs to the return type, so an optional callback that returns something is written in parentheses: `(Function(Item) -> Text)?`.
- The analyzer checks both sides. A call through an annotated name with the wrong number of arguments is `E0206`, and an argument of the wrong type is `E0301`. A function or lambda given where a function type is expected is `E0301` when it requires more parameters than the type passes (it may declare fewer), when an annotated parameter cannot accept the type passed to it, or when its known return type does not fit.
- At run time, binding a value to a function type checks that it is a function requiring no more parameters than the type passes (`TypeError`). Parameter and return types are not checked again when it is called.

### Properties of built-in values

`Length` is a property of `Text`, `List`, `Map` and `Range`: `todos.Length`. Reading it inside a binding tracks the underlying state like any other read.

### Truthiness, equality, ordering

- Conditions must be `Condition` or `null`. `null` counts as false. Any other type in a condition is a `TypeError`, so a check for presence is written `value != null`. `!`, `&&` and `||` accept the same two types, treat `null` as false, and always produce a `Condition`.
- `==` compares numbers by value (`1 == 1.0`), strings, lists and maps structurally, and everything else by identity. Values of different types are unequal.
- `<`, `<=`, `>`, `>=` work on numbers, strings (by Unicode scalar order), durations, members of one enumeration (by declaration order), and lists compared element by element. Other combinations throw `TypeError`.

## Operators

From highest precedence to lowest:

| Level | Operators | Notes |
| --- | --- | --- |
| 1 | `A.B` `A?.B` `A[I]` `A?[I]` `F(X)` `F?.(X)` | Postfix, left to right. |
| 2 | `**` | Right associative. `-2 ** 2` is `-4`. |
| 3 | `-X` `!X` | Prefix. |
| 4 | `*` `/` `%` | `/` always yields a `Number` and throws `ArithmeticError` when the divisor is zero. `%` follows the sign of the divisor. Floor division of integers is `Math.FloorDivide(dividend, divisor)`. |
| 5 | `+` `-` | Numbers, durations, text + text, list + list. Mixed text and non-text is a `TypeError`. An `Integer` combined with a `Number` gives a `Number`. |
| 6 | `..` `..=` | Range construction. |
| 7 | `<` `<=` `>` `>=` `in` `is` | `X in List`, `Key in Map`, `Part in Text`. `X is Type` tests a type. |
| 8 | `==` `!=` | |
| 9 | `&&` | Short circuit. |
| 10 | `||` | Short circuit. |
| 11 | `??` | Right side evaluated only when the left is `null`. |
| 12 | `|>` | `X |> F` is `F(X)`. `X |> F(A)` is `F(X, A)`. |

An inline conditional `if Condition then A else B` sits below all of these and extends as far right as it can.

Assignment operators, valid only as statements: `=  +=  -=  *=  /=  %=  **=  ??=`. Targets are a variable, a member `A.B`, or an index `A[I]`.

Indexing: lists and strings accept negative indexes counted from the end. Out of range throws `IndexError`. Slices use ranges: `A[1..3]`, `A[..2]`, `A[2..]`, `A[..]`. Map member access `settings.key` and `settings["key"]` yield `null` for a missing key; `?.` guards against a `null` receiver.

After `.` or `?.`, any identifier is a member name, including reserved words (`data.from`).

Spread: `[...first, ...second]`, `Map(...defaults, name: value)`, `action(...arguments)`.

Destructuring works in `let`, `constant`, `for` and `match`. A missing list element binds `null`:

```
let [first, second] = pair
let Map(x, y: top, ...others) = origin
for [name, item] in settings
  Print(name, item)
```

## Declarations and scope

| Form | Meaning |
| --- | --- |
| `let name = value` | Mutable binding. |
| `constant name = value` | Immutable binding. The value itself can still be a mutable list or map. |
| `state name = value` | Reactive binding, see Reactivity. Allowed at top level and directly in `window` and `component` bodies. Add `secret` last to mask the value in logs, `Dump`, `ctrl inspect`, storage exports and screenshots; a secret state cannot be `persisted` (`E0412`). Add `shared "key"` after the value to keep the state in the machine data store under that key, shared live with every script that uses the key, or `persisted` to keep it privately between runs. A shared state cannot also be `persisted` or `secret` (`E0418`). Add `persisted` after the value to keep it between runs, and `formerly oldName` after that when the state has been renamed. Both need a single-line value, and `formerly` also works without `persisted` to carry a renamed state across a hot reload. The grammar accepts `state` in any block, and the analyzer reports one outside those places as `E0408`. |
| `derive name = value` | Cached computed value that updates when its dependencies change. |
| `effect` and a block | Code that reruns when the states it reads change. |

- Scope is lexical and block based. A name cannot be declared twice in the same scope. A nested scope may shadow an outer name.
- Closures capture variables by reference. A `for` loop creates a fresh binding per iteration. Blocks of every kind, including `catch` and loop bodies, can assign enclosing `let` variables.
- Top-level declarations and entities are hoisted: they can be used before the line that declares them. Top-level `let`, `constant` and `state` initializers run in file order, and reading one before it is initialized throws `ReferenceError`.
- Name lookup order: local scopes, module top level, imports, built-in namespaces, types, enumerations, widgets and globals.
- **Built-in names are protected.** Declaring a top-level entity, function, record or enumeration with the name of a built-in namespace, global function, type, enumeration or widget is error `E0402`, because it would change what existing built-in calls mean. Values cannot collide with them, because built-in names are PascalCase and values are camelCase.
- Entities, functions, records and enumerations share one namespace per module, so a window and a function cannot both be called `Main`. Values are camelCase and cannot collide with any of them.

## Functions

```
/// Adds two numbers.
function Add(first, second = 1)
  first + second

function Double(value) => value * 2
function Report(message, ...details)
  Print(message, details)

function Fetch(address: Text, timeout: Duration = 5Seconds) -> Map
  ...

constant sum = (first, second) => first + second
```

- A function returns the value of its last expression, or the value of `return`. A function whose last statement is not an expression returns `null`.
- Parameters may have defaults, which are evaluated at call time, left to right, and may refer to earlier parameters. A rest parameter `...name` collects the remaining positional arguments into a list, and parameters after it can only be passed by name. Its annotation is the type of the list (`...files: List<Text>`).
- Calls take positional arguments first, then named arguments: `Fetch(address, timeout: 2Seconds)`. An unknown name, a duplicate, or a missing required argument is an error.
- A lambda body is a single expression. Anything that needs statements is a named function, which can be declared inside another function or block and passed by name. A call argument that uses `_` as a value, and is not itself a lambda, is a one-parameter lambda on the item: `items.Where(!_.Done)` is `items.Where(item => !item.Done)`. There must be exactly one `_` in the argument and it may not be nested inside another such argument (`E0414`); anything more complex is a written lambda. A lambda, or any function passed as a value (`items.Select(Rank)`), may declare fewer parameters than its caller passes (`items.Where(item => ...)` ignores the index). Callbacks given to built-in methods may call suspending functions, which are awaited in turn, but inside a binding they may not.
- Functions are values. Recursion is allowed; call depth is limited to 10,000 frames and exceeding it throws `StackError`.
- Methods on built-in values are called with dot syntax (`text.Trim()`, `items.Add(item)`). Scripts do not define methods; use functions and `|>` instead.
- A script's entry function, if it has one, is named `Main`.

### Annotations on functions

| Annotation | Effect |
| --- | --- |
| `@Exclusive` | While a call is running (including suspended), further calls are ignored and return `null`. Useful for button handlers that run slow commands. |
| `@Queued` | Calls run one at a time in arrival order. |
| `@Debounced(delay)` | A call waits until `delay` has passed with no further call, and each new call replaces the waiting one. Calls return `null` immediately. Useful for search-as-you-type. |

Annotations are written on the lines before `function`, after any doc comment.

## Control flow

```
if x > 3
  Big()
else if x > 1
  Medium()
else
  Small()

constant size = if x > 3 then "Big" else "Small"
if ready then Start()

for item in items
  Print(item)

for index in 0..10
  Print(index)

for [name, item] in settings
  Print(name, item)

for line in running.Lines
  Print(line)

while condition
  Step()
```

- A statement that begins with `if` is always an if-statement. With `then` it is the inline form, which must be complete on its line, and a block `if` takes `else if` and `else` in block form. Conditionals are expressions. Without `else`, a false condition yields `null`. Inline conditionals chain: `if A then 1 else if B then 2 else 3`.
- `for` iterates lists, ranges, strings (by scalar), maps (yielding `[key, value]`), and streams (suspending until the next item). `break` and `continue` apply to the nearest loop. Modifying a list while iterating it is allowed and iteration sees the live list. Iterating a map or a set uses a snapshot of its entries taken when the loop starts.
- `return` leaves the nearest function.

## Pattern matching

```
match value
  0 => "Zero"
  1..=9 => "Small"
  "A" | "B" => "Letter"
  null => "Nothing"
  [first, ...rest] => "List starting with {first}"
  Map(isDirectory: true, name) => "Directory {name}"
  amount if amount < 0 => "Negative"
  is Text => "Some text"
  == limit => "Exactly the limit"
  _ =>
    Log.Warning("Unexpected value")
    "Other"
```

An arm is `Pattern => Statement` on one line, or `Pattern =>` followed by an indented block.

Patterns: literal, enumeration member (`Page.Overview`), range, `_`, an identifier (binds the value), `Pattern | Pattern` alternatives, list patterns with an optional `...rest`, map patterns `Map(key: Pattern, name, ...rest)` and record patterns `TodoItem(Done: true, Description: description)` (extra keys or fields are allowed). In a map pattern a bare `name` is shorthand for `name: name`, binding the camelCase key to a variable of the same name. A record pattern always writes the field and what it binds (`Description: description`), because field names are PascalCase and bindings are camelCase, so the bare form is an error there. `is Type` tests, `== Expression` equality against an existing value (a `headerExpr`, so `== limit =>` is never read as a lambda), and an `if` guard after any pattern. `is A | B` tests a union of types, so combining a type test with other patterns takes separate arms. Ranges in patterns may be open (`1..`, `..9`). Arms are tried in order. `null` is the no-op statement, so an arm that does nothing is `Pattern => null`. If no arm matches, `MatchError` is thrown, and the analyzer warns about a `match` without a catch-all arm unless it is provably exhaustive over `Condition` or over every member of an enumeration.

## Errors

```
enumeration SettingsProblem
  MissingKey

try
  constant data = Json.ReadFile("Settings.json")
  Apply(data)
catch failure
  Log.Error("Settings failed: {failure.Message}")
finally
  CleanUp()

throw Error(SettingsProblem.MissingKey, "Missing key", Map(key: "Theme"))
throw "Plain text"
```

- Any value can be thrown. A thrown non-error value is wrapped as an `Error` of kind `ErrorKind.UserError` with the value in `Data`.
- `Error(kind, message, data = null)` creates an error value. Its `StackTrace` is filled when thrown. The kind is a member of any enumeration, so scripts define their own kinds with an `enumeration` declaration and test them with `failure.Kind == SettingsProblem.MissingKey`.
- `try`, `catch` and `finally` yield a value when they are the last statement of a block: the value of the `try` block, or of the `catch` block when it ran.
- Built-in kinds are the members of `ErrorKind`: `TypeError`, `ValueError`, `IndexError`, `ReferenceError`, `ArithmeticError`, `MatchError`, `StackError`, `CycleError`, `ParseError`, `InputOutputError`, `ProcessError`, `PermissionError`, `TimeoutError`, `CancelledError`, `NetworkError`, `DatabaseError`, `UnsupportedError`, `NotFoundError`, `AssertionError`, `UserError`. Where this documentation says something throws `TypeError`, the error's kind is `ErrorKind.TypeError`.

## Concurrency

- Every handler invocation, effect run, timer tick, service body and `Main` call is a **task**. Tasks of one instance run one at a time. A task runs until it finishes or reaches a **suspension point**, then another task may run.
- Suspension points: any call to a host function that does input, output or waiting (`Process.Run`, `Process.Output`, `FileSystem.*`, `Time.Sleep`, `Runtime.Execute`, dialogs, stream reads), and `Wait()` on a task or any other handle.
- Because code between suspension points cannot be interrupted, state read and written without a suspension in between is consistent.
- `Task.Start(Work, input)` starts the call as a new task and returns a `Task` handle immediately, and `task.Wait()` suspends until the task finishes and yields its result or rethrows its error, as `Process.Wait()` and `Instance.Wait()` do for their handles. Waiting for a task that was cancelled throws `CancelledError`. The new task first runs when the calling task next suspends or finishes. Cancelling a task also cancels every task it started with `Task.Start`, and a cancelled task throws `CancelledError` where it is waiting, so tell cancellation from failure with `failure.Kind`. Calling a suspending function directly waits for it implicitly, so `Task.Start` and `Wait()` are only needed for real concurrency. There are no `async`, `await` or `spawn` keywords: writing one gets diagnostic `E0415`, which names `Task.Start` and `Wait()`.
- Stopping an instance cancels all of its tasks. A cancelled task throws `CancelledError` at its next suspension point, and `finally` blocks run.
- Bindings (property expressions, `derive`, and `Canvas` draw handlers) must be synchronous and free of side effects. Calling a suspending function, assigning to state, or starting a task inside one throws `ValueError`, and the analyzer reports it where it can see it.

## Reactivity

`state` declares a reactive cell:

```
state count = 0
state todos: List = []
derive remaining = todos.Where(todo => !todo.Done).Length
effect => Log.Information("{remaining} todos left")
```

- **Dependency tracking.** While a binding, `derive`, or the synchronous part of an `effect` runs, every state read is recorded as a dependency, including reads made by functions it calls. Handlers and other tasks do not track. The one exception is `on Draw` on a `Canvas`, which is a tracking context.
- **Updates.** Assigning a state marks its dependents dirty. Assigning an equal primitive value does nothing. Assigning a list or map always notifies. Mutating a list or map (methods like `Add` and `RemoveAt`, index assignment, member assignment) notifies every state that reaches the container, directly or through nested containers.
- **Batching.** All writes made during a task slice are collected. Derived values are recomputed lazily when next read. Effects and node bindings update after the slice ends, once per slice, so intermediate states are never observed.
- **Cycles.** A derive or effect that depends on itself throws `CycleError` naming the states involved.
- **Effects.** An effect runs once at startup, then again whenever a dependency changes. Dependencies are recorded only until the first suspension point. `OnCleanup(action)` registers a function that runs before the next run of the effect and when its owner is destroyed. The built-in `Untrack(action)` runs the function without recording dependencies and returns its value.
- **Scope of state.** A state at top level belongs to the instance. A state declared in a `window` or `component` body belongs to that window or component instance.
- **Shared state.** `state volume = 50 shared "audio/volume"` keeps the value in the machine data store under a key, so every script that declares the same key reads and writes the same value. A write from any script reaches every instance that reads the key within a frame, a write is last-writer-wins, and the initializer is stored only if the key is absent and the script has `WriteStore`; a script with only `ReadStore` uses the initializer as a local fallback and never writes. The value must be Json-serializable like a persisted one. The key is a string literal so tooling can list who uses which key.
- **Persistence.** `state volume = 50 persisted` keeps the value between runs. On start, a stored value replaces the initializer when it is present and can be converted to the annotation. Conversion follows the rules of `FromMap`: a record gains defaults for fields added since it was saved and drops fields that no longer exist, text becomes the annotated number, color, duration or enumeration member (by name), and nested records and lists convert recursively. A stored value that cannot be converted, for example a required field added without a default or an enumeration member that was removed, is never discarded silently: the state starts from its initializer, the old value is kept in the storage file under a `rejected` entry for that state, and a warning naming the state and the reason is logged and shown in `ctrl inspect`. A state declared `formerly oldName` reads the value saved under the old name when there is none under the new one, so renaming a persisted state loses nothing, and the old name can be removed once every user has run the new version. Every change is saved, batched to at most once per 500 milliseconds, to the application's storage. The value must be serializable to Json: numbers, strings, booleans, `null`, colors, durations, enumeration members, records, and lists and maps of them. Storage is per application: it is named by the `application` `Name` turned into a file-safe form, or by the file name without its extension when there is none. Two files with the same name share storage, and the runtime logs a warning when it notices two different files claiming one name. `persisted` is allowed only on top-level states (`E0407`), and the same store is reachable with the `Storage` namespace.

## Modules

```
import "Helpers.ctrl"                 // names merged into this module
import "Library/Theme" as ThemeKit    // namespaced
import FormatSize, ParseSize as Parse from "Units.ctrl"
import styles from "Library/Theme"    // apply the type styles of that module
import "lib:Common"                   // from the shared library folder
```

- Paths are relative to the importing file. `~/` expands to the home directory, absolute paths are allowed, and `lib:Name` resolves in the user's shared library folder. The `.ctrl` extension is optional. A path naming a directory resolves to `Index.ctrl` in it.
- Imports run depth first, once per instance, so module-level state is per instance. Import cycles are an error that lists the cycle.
- A name imported without `as` that collides with another name in the module is an error.
- **Qualified names.** After `import "Library/Theme" as ThemeKit`, everything the module exports is written `ThemeKit.Name`, in expressions and also wherever a declaration names a component, style or theme: a node line (`ThemeKit.Card("Disks")`), `style for ThemeKit.Card`, `extends ThemeKit.Primary` on a style and `extends ThemeKit.Ocean` on a theme. The dots of a qualified node name touch both names, which tells `ThemeKit.Card` from a node followed by a name path (`Text todo.Description`). An automatic node name uses the last part (`ThemeKit.Card("Disks")` is `DisksCard`). An alias or member that does not exist is `E0201`.
- **Type styles are applied only on request.** Importing names from a module never changes how the instance looks. The top-level type styles (`style for Button`) of the entry file always apply. Those of another module apply, to the whole instance, only when its styles are requested with `import styles from "path"` by the entry file, or by a module whose own styles are requested. This form imports no names, so a script that wants both writes two imports. When several top-level type styles match one property, the order of requests decides: each module's requested modules are taken in the order of its `import styles` lines, followed by the module's own type styles, a module counts once at the first place it is reached, and later entries win. A requested module's top-level type styles apply even when marked `private`. So a file beats what it requests, and a later request beats an earlier one. `import styles from` is always this request; a value that happens to be named `styles` is imported together with another name or under another name (`import styles as palette from "Colors"`).
- Everything declared at top level is importable except items marked `private`. Imported `application` entities are ignored; only the entry file's `application` applies.
- Import paths must be string literals so tooling can resolve them without running code.
- Every module in the graph must be trusted on its own, by its hash or by a trusted directory. Trust is never transitive, and `lib:` files are not implicitly trusted. A module must be owned by the user and not lie in a group- or world-writable folder unless it is trusted by hash.

## Entities

An entity is a top-level named definition: `window`, `component`, `function`, `enumeration`, `record`, `style`, `theme`, `timer`, `service`, `tray`, `test`, plus the singleton `application` and the instance-level `on` handlers. Entities share one namespace with functions, records and enumerations, and each is also a value usable in expressions (for example `Editor.Open()`).

### application

At most one per entry file. It holds metadata, one property per line:

```
application
  Name: "Disk Usage"
  Description: "Shows free space on mounted disks"
  Singleton: true
  KeepAlive: false
  Permissions: [Permission.Shell, Permission.ReadFiles]
```

| Property | Meaning |
| --- | --- |
| `Name` | Display name. Defaults to the file name. |
| `Description` | Shown in listings. |
| `Singleton` | If true, starting the file while an instance of it is running reloads that instance and focuses its windows instead of starting another. Default false. |
| `KeepAlive` | If true, the instance keeps running with no windows, timers or tasks. Default false. |
| `Permissions` | A list of `Permission` members the script needs: `Shell`, `ReadFiles`, `WriteFiles`, `RunScripts` (start other ctrl files), `ClipboardRead`, `ClipboardWrite`, `Environment`, `Network`, `Dbus`, `ReadWindows`, `ControlWindows`, `ControlInput`, `CaptureScreen`, `GlobalHotkeys`, `ReadProcesses`, `ReadStore`, `WriteStore`, `Power`, `Compositor`, `Agents`. When present, host calls outside the list throw `PermissionError`. When absent, a script run directly asks for full access and the approval says so in red, and a script in a trusted directory gets that directory's ceiling. `Permission.Shell` can reach anything the user can, so granting it makes the other entries advisory, and `ControlInput` and some `Dbus` services are equivalent to it. The effective permissions of an instance never exceed what the user approved, and a reload cannot widen them. |
| `StorePaths` | A list of data store key prefixes (`"settings/"`) that `ReadStore` and `WriteStore` are limited to, plus any `app/<other>/` areas the script may reach. Without it the permissions cover every key except other applications' `app/` areas. |
| `Paths` | A list of folders (a leading `~` is the home folder) that `ReadFiles` and `WriteFiles` are limited to. Without it they cover the user's files outside the protected locations. |
| `Callable` | If true, other scripts that hold `RunScripts` may call this instance's public functions and send it messages. Default false. |
| `SharedStorage` | If true, other files that also declare it may share this application's storage. Default false. |
| `MaximumMemory` | An optional limit, as a byte count, after which the instance is stopped as failed. It is checked once a second, so it does not bound a single long step. Independently of it, the `ctrl` process never uses more than a quarter of the machine's memory for script data; an allocation past that fails with an error. |

### Functions as entities

Any public top-level `function` is an externally callable command. `ctrl call` invokes it by name with JSON-compatible arguments, and `Instance.Call` does the same from another script. The doc comment and parameter names and defaults are published in listings.

### enumeration

```
enumeration Page
  Overview
  Details
  Settings

enumeration Priority
  Low = 1
  Normal = 5
  High = 10

state current: Page = Page.Overview
```

An enumeration is a fixed set of named choices. It replaces every place a script would otherwise compare against a string.

- Members are listed one per line, or separated by commas. A member may be given a literal `Value` (an integer, number or text); without one, its `Value` is its zero-based position.
- A member is a value of the enumeration's type: `Page.Overview is Page`. Members are compared by identity, and `<` and `>` order members of one enumeration by declaration order.
- Every member has `Name` (a string) and `Value`. `ToText` gives the name.
- The enumeration itself has `Members()` (a list in declaration order) and `Parse(text, fallback)`, which turns external text such as input read from a file into a member. `Parse` throws `ValueError` for an unknown name unless a fallback is given.
- Members serialize to Json as their name. Reading one back is explicit, through `Parse`.
- A string is never accepted where an enumeration member is expected. The analyzer reports it with the member to use instead (`E0301`).
- **Shorthand.** A member written with a leading dot (`.Center`) is resolved against the enumeration expected at that position: the annotation of a property, parameter or state, the declared return type, the other operand of `==` and `!=`, the branches of an inline `if`, and the elements of a list whose expected type is a list of that enumeration (`Permissions: [.Shell, .Network]`). Where the expected type is unknown, or is a known type that is not an enumeration (`function F() -> Integer` returning `.Success`), the analyzer reports `E0413` with the candidate enumerations. The shorthand never starts a line, because a line that starts with `.` continues the previous one, so `match` arms and any line of its own use the qualified form (`Page.Overview`), which always works.
- Built-in properties and functions take members of built-in enumerations, such as `Alignment.Center` and `ButtonVariant.Primary`. They behave exactly like script enumerations and are listed with the library.
- An enumeration is importable unless marked `private`, and shares the module namespace.

### record

```
record TodoItem
  Identifier: Integer
  Description: Text
  Done: Condition = false

constant item = TodoItem(Identifier: 1, Description: "Buy milk")
item.Done = true
constant renamed = item.With(Description: "Buy oat milk")
```

A record is a named shape for data. It is the preferred form for anything with a known set of fields, and a map is for data whose keys are not known in advance.

- Fields are listed one per line: a name, an annotation, and an optional default. A field without a default is required. A default is evaluated each time a record is constructed, so `Uuid.New()` gives every record its own value, and the same holds when `FromMap` fills a missing field. A renamed field is written `DueDate: Integer? = null formerly Due`, so data saved or read under the old name still converts.
- A record is constructed by calling it with named arguments, or positionally in declaration order. Missing, unknown or mistyped fields are reported by the analyzer where it can see them, and throw `TypeError` or `ValueError` at run time otherwise.
- One field may be marked `key` (`Identifier: Integer key`). It identifies a record in lists, so `for todo in todos` needs no `key` clause. Enumeration members, strings and numbers are their own keys, and the built-in records used as list items have keys (`DiskInformation.Mount`, `DirectoryEntry.Path`, `DesktopWindow.Identifier`, `ProcessInformation.ProcessId`). A `for` over items with no key still needs a `key` clause or is matched by index with a warning.
- Records are mutable, with reference semantics and structural equality. Mutating a record reachable from a state notifies the state.
- Member access is checked. The analyzer knows the record type of annotated values and of constructor results, and reports an unknown field with the nearest match.
- Members of a value: its fields, `With(Description: value, ...)` (a copy with changes, named by field), `ToMap(keyStyle = KeyStyle.AsWritten)`, `Clone()`.
- Members of the record itself: `Fields()` (a list of field names), `FromMap(map)` and `FromJson(text)`. They convert external data: keys are matched to field names ignoring case, underscores and hyphens (`current_weather` matches `CurrentWeather`), text is converted to the annotated number, boolean, duration, color or enumeration member (by name), which is what Csv and form data provide, and fields annotated with records and lists are converted recursively. A missing required field or a value that cannot be converted throws `ValueError` naming the field.
- `Json.Serialize` writes a record as an object keyed by field names, and `ToMap` returns the same keys as a map.
- Records have no methods and no inheritance. Behavior lives in functions.
- A record is importable unless marked `private`, and shares the module namespace.

### window

```
window MainWindow
  Title: "Disk Usage"
  Width: 480
  Height: 320
  Column
    ...

window Editor(filePath: Text) hidden
  Title: "Editing {filePath}"
  ...
```

- **Asking.** `Confirm.Ask(arguments)` on a `hidden` window opens a new window as `Open` does, suspends until it closes and returns its result, so a dialog is used like a function:

```
window Confirm(message: Text) hidden
  Title: "Please confirm"
  Kind: .Dialog
  Column
    Text message
    Row
      Button "Cancel" => thisWindow.Close(false)
      Button "Delete" => thisWindow.Close(true)

function DeleteAll()
  if Confirm.Ask("Delete everything?") == true
    Clear()
```

  The result is the argument of the `Close` call that closed the window. A window closed any other way (the title bar, `Close()` without an argument, the instance stopping its windows) gives `null`, so compare with the value you expect. A `Close` handler that cancels keeps the window open, discards that call's result and leaves the callers waiting. When the task waiting in `Ask` is cancelled, the window it opened is closed at once, without running its `Close` handlers. `Ask` and `Wait` suspend, so they cannot be used in bindings. `Ask` exists only on `hidden` windows (`E0204` otherwise).
- A window is a template. A window without `hidden` is opened once at startup, and the entity's own members (`MainWindow.Close()`, `MainWindow.Focus()`, `MainWindow.Title`) act on that window. Its parameters must all have defaults, except for a `hidden` window, whose parameters are supplied by `Open`. `MainWindow.Open()` opens a window that was closed, and `Focus()` on a closed window does the same. The entity's readable members (`MainWindow.Title`, `MainWindow.Width`) describe the open window.
- A `hidden` window is opened by calling it: `Editor.Open("Notes.txt")` creates a new window and returns a `Window` handle. Handle members: `Close()`, `Focus()`, `Minimize()`, `Maximize()`, `Restore()`, `Title`, `Width`, `Height`, `IsOpen`, `IsMaximized`, `IsMinimized`. `Close(result = null)` closes the window with a result, and `Wait()` (*suspends*) returns that result once the window has closed, at once if it already has. `Focus()` asks the desktop to raise and focus the window. Where the desktop refuses to let a window take focus (Wayland), it marks the window as needing attention instead, and it never throws.
- The body holds window properties, declarations (`state`, `let`, `derive`, `effect`, `function`), event handlers, shortcuts, and nodes. Nodes are laid out in a column that fills the window. Inside the body, `thisWindow` is the handle of the window instance (`thisWindow.Close()`), which is how a window opened with `Open` refers to itself. Closing a window does not cancel tasks it started, and only stopping the instance does. The runtime draws an unremovable header strip with the instance name and file on every script window (except for scripts that lie entirely in a system folder, see Instances), ignores `AlwaysOnTop` and `FullScreen` while an approval is pending, and does not let a script use `ctrl` as a window or dialog title, so a script cannot imitate an approval.

Window properties:

| Property | Type | Default | Notes |
| --- | --- | --- | --- |
| `Title` | Text | file name | |
| `Width`, `Height` | Number | 640, 480 | Size in logical pixels. Both are bindings, so changing the value resizes the window, and `MainWindow.Width` reads the current size. |
| `MinimumWidth`, `MinimumHeight`, `MaximumWidth`, `MaximumHeight` | Number | none | |
| `Resizable` | Condition | true | |
| `Decorated` | Condition | true | False gives a borderless window. |
| `FullScreen` | Condition | false | |
| `AlwaysOnTop` | Condition | false | Honored on X11; best effort elsewhere. |
| `Transparent` | Condition | false | Needs a compositor. |
| `Kind` | WindowKind | `WindowKind.Normal` | `Normal`, `Dialog`, `Popup`, `Tool`. A dialog is modal to its `Parent`. A popup is borderless and closes when it loses focus. |
| `Parent` | Window | none | Owning window for dialogs and popups, given as a window handle or as the name of a window entity (its open window). |
| `Icon` | Text | none | Path to an image. |
| `Background` | Color | theme `Background` | |
| `Style` | style or list | none | Styles applied to the window itself, see Styling windows. |
| `Opacity`, `CornerRadius`, `Shadow`, `BorderWidth`, `BorderColor`, `Padding` | as for nodes | none | The style properties of the same names apply to the window, see Styling windows. |
| `ResizeBorder` | Number | 6 | Width in pixels of the invisible border that resizes an undecorated window. |
| `RememberGeometry` | Condition | false | Keeps the size and maximized state between runs. The position cannot be restored on Wayland and is not attempted anywhere. |

The initial position cannot be set. On Wayland the compositor decides, and scripts get the same behavior on X11.

Window events: `Open`, `Close(event)`, `Resize`, `GotFocus`, `LostFocus`, `KeyDown(event)`, `Drop(paths)` for dropped files. A `Close` handler may suspend: the window stays open until it finishes, and calling `event.Cancel()` before it finishes keeps the window open.

### Styling windows

A window is styled like a node. Its `Background`, `Opacity`, `CornerRadius`, `Shadow`, `BorderWidth`, `BorderColor` and `Padding` properties, its `Style` list, and the text properties that its content inherits (`Color`, `Font`, `FontSize` and the others) all apply to the window itself, and a type style can be written for a window too (`style for Window`).

What the script can style depends on who draws the window's frame:

- **Decorated windows** (`Decorated: true`, the default) have their title bar and borders drawn by the desktop, so they follow the desktop's theme and cannot be styled by a script. Everything inside the client area can be.
- **Undecorated windows** (`Decorated: false`) have no frame at all, and the script styles and builds all of it. The `TitleBar` node supplies a title, a drag region and window buttons in one line, and any node can be a drag region with `WindowDrag: true`. Edges within `ResizeBorder` pixels resize the window. `Transparent: true` with `CornerRadius` and `Shadow` gives a rounded window with a soft shadow, which needs a compositor; without one the window stays square and opaque, and nothing fails.

```
window MainWindow
  Decorated: false
  Transparent: true
  CornerRadius: 12
  Shadow: Shadow(X: 0, Y: 8, Blur: 24, Spread: 0, Color: #00000066)
  Background: Theme.Surface

  Column
    TitleBar
      Buttons: [.Minimize, .Close]

    Row
      WindowDrag: true
      Text "A custom header"

    ...
```

### component

```
component Card(title: Text, subtitle = null)
  Column
    Padding: 12
    Background: Theme.Surface
    CornerRadius: 6
    Text(title)
      FontWeight: FontWeight.Bold
    if subtitle != null
      Text(subtitle)
        Color: Theme.TextMuted
    slot
```

Used inside a window body or another component:

```
Card("Disks", subtitle: "Mounted")
  Width: 300
  Text "Body goes into the slot"
```

- Parameters are reactive: reading one in a binding tracks it. Parameters can be functions, which is how components report events to their user.
- A component body holds declarations and one or more nodes. `slot` marks where the caller's child nodes are placed.
- **Recursion must end.** A component may use itself, directly or through others, when an `if`, `for` or `match` ends the recursion. A component that always contains itself, through the nodes written outside those (at the top of its body or inside widgets), is `E0422`. At run time components nest at most 200 deep and a window holds at most 20,000 widgets and components at a time. Exceeding either throws `StackError`, which ends that build with one error instead of using up memory. Long lists belong in `ListView` or `TableView`, which build only the visible rows.
- **Named slots.** A component may have, besides the unnamed slot, any number of named ones (`slot Header`, `slot Footer`, PascalCase). The caller fills a named slot with `slot Name` followed by an indented block, written directly in the body of the component's usage; all other child nodes go to the unnamed slot:

```
component Page(title: Text)
  Column
    Row
      Text title
      slot Actions
    slot
    slot Footer

Page("Contacts")
  slot Actions
    Button "Add" => Add()
  Text "Main content"
```

  `slot` and `slot Name` without a block are placeholders of the component being declared. `slot Name` with a block fills a slot of the component whose usage it is directly inside, so a component passes its own slot on by putting a placeholder inside a filling block. A bare `slot` or `slot Name` placeholder written directly in a component usage is unnamed content, so it passes the enclosing component's content for that slot into the used component's unnamed slot. A slot that is not filled shows nothing. Declaring a slot twice in one component, filling a slot twice in one usage, filling a slot the component does not have, a filling block anywhere but directly in a component usage, a bare `slot` with a block (unnamed content is written directly), and unnamed content given to a component that has no unnamed slot are all `E0421`.
- In a usage, the lines that would apply to a node apply to the component's root node: properties and two-way bindings, event handlers (also `=>`), shortcuts, state blocks and part blocks. A name that is a part of the root widget, followed only by properties and state blocks, is its part block, and a part the root does not have is `E0416`. The other nodes and slot items are the slot content. These lines need a single root: on a component that never has one (two or more node lines, or none) they are `E0204` (`E0416` for a part block). When `if`, `for`, `match` or a slot decides the root, `check` accepts them, and the usage fails at run time unless exactly one root exists when it is built.
- Each instance of a component has its own `state`. Instances are identified by their position in the tree plus an optional `key` (see node control flow), and keep their state across updates and hot reloads while their identity holds.

### style

```
style Primary
  Background: Theme.Accent
  Color: Theme.AccentText
  PaddingHorizontal: 14
  PaddingVertical: 8
  CornerRadius: 6
  Hover
    Background: Theme.Accent.Lighten(0.1)
```

Applied to nodes:

```
Button "Save"
  Style: Primary

Button "Save"
  Style: [Primary, Wide]
```

A style is a named set of properties, state blocks and part blocks. A node's `Style` property takes one style or a list, applied in order with later entries winning.

#### Styling by widget type

A style can be tied to a widget kind with `for`, so one declaration restyles every control of that kind:

```
style for Button
  CornerRadius: 6
  PaddingHorizontal: 14
  Hover
    Opacity: 0.9

style Primary for Button
  Background: Theme.Accent
  Color: Theme.AccentText
```

`style for Button` is a type style: it applies without being named, to every `Button` of the instance when it is declared at the top level of the entry file or of a module whose styles are requested (see Modules). `style Primary for Button` is a named style that only a `Button` may list in `Style`, and the analyzer reports another widget using it (`E0416`). A style declared inside a `window` or `component` body applies only to that window or component and its descendants, and a style declared in the body of a `theme` applies while that theme is active. A type style can be declared for any built-in widget or any component.

#### Building a style from other styles

A style can extend one or more named styles and add to them or override them:

```
style Rounded
  CornerRadius: 8
  Hover
    Opacity: 0.9

style Primary for Button extends Rounded
  Background: Theme.Accent
  Color: Theme.AccentText

style Danger for Button extends Primary
  Background: Theme.Danger

style Pill extends Rounded, ThemeKit.Wide
```

- The result is the bases applied in order, later ones winning, with the style's own items on top. Each base brings everything it inherits, so a later base wins even over an earlier base's override of a property they get from a shared ancestor. A `null` value, written or computed, keeps the value beneath it. State blocks and part blocks merge property by property in the same way, and an active state block still beats a plain property.
- A base is a named style, possibly from another module, and its expressions are evaluated where it was declared. A type style may extend named styles (`style for Button extends Rounded`), but nothing can extend a type style, which has no name.
- A style with `extends` needs no body.
- A base declared `for` a widget limits the extending style to that widget: it inherits the restriction when it has no `for` of its own, and a different `for`, or two bases for different widgets, is `E0416`. A base that is not a named style, and a cycle of bases, is `E0420`.

#### Styling the parts of a control

Controls are made of parts, and a style or a node body can style a part by writing the part's name alone on a line with an indented block of properties (and state blocks) below it:

```
style Fancy for Slider
  Track
    Height: 4
    Background: Theme.Border
  Fill
    Background: Theme.Accent
  Thumb
    Width: 16
    Height: 16
    CornerRadius: 8
    Hover
      Background: Theme.Accent.Lighten(0.2)
```

The parts of each widget are listed with the widgets. A part block resolves like the node's own styling, for the part. A name that is neither a part of the enclosing widget nor a node is error `E0416`, listing the parts that exist.

### theme

```
theme Ocean extends Dark
  Accent: #06b6d4
  CornerRadius: 8

UserInterface.SetTheme(Ocean)
```

A theme sets tokens, extends another theme (`Dark` and `Light` are built in; `extends` defaults to `Dark`, and the base may be a qualified name), and is activated with `UserInterface.SetTheme`. The global `Theme` object gives reactive access to the active tokens (`Theme.Accent`).

A theme can define tokens of its own (`Brand: #7c3aed`, read as `Theme.Brand`), load fonts (`Fonts: ["~/Fonts/Inter.ttf"]`, after which the family name can be used in `Font`), and carry type styles that restyle controls while the theme is active:

```
theme Ocean extends Dark
  Accent: #06b6d4
  Brand: #7c3aed
  Fonts: ["~/Fonts/Inter.ttf"]

  style for Button
    CornerRadius: 999
```

Because a theme can restyle every control, switching the theme with `UserInterface.SetTheme` changes the whole look of an instance at once.

### timer

```
timer Tick every 1Second => now = Time.Now()

timer Reminder after 5Minutes paused
  Desktop.Notify("Stretch")
```

`every` repeats and `after` fires once. `paused` creates it stopped. Members: `Start()`, `Stop()`, `IsRunning` (reactive). A tick that is still running when the next is due is skipped, not queued.

### service

```
service Watcher restart 2Seconds
  for change in FileSystem.Watch("/etc/hosts")
    Log.Information("Hosts file changed")
```

A service is a long-running task started with the instance and cancelled when it stops. With `restart`, a service that ends by throwing is restarted after the delay (default 1 second). Without it, the error is logged and the service stays stopped.

### tray

```
tray StatusIcon
  Icon: "media-playback-start"
  Tooltip: "Media controller"
  on Click => Toggle()

  MenuItem "Play or pause"
    on Click => Toggle()

  Separator

  MenuItem "Quit"
    on Click => Exit()
```

A tray entity puts an icon in the desktop's notification area, with a menu built from `MenuItem`, `Separator` and `Menu` nodes (the same nodes a window's `MenuBar` uses).

- `Icon` is a freedesktop icon theme name or an image path. `Tooltip` is text. `Visible` (default true) shows or hides it.
- Events: `Click` (primary activation), `RightClick`, `Scroll(event)`.
- Every property of the tray and of its menu items is a reactive binding like any other node, so `Icon`, `Tooltip`, `Visible`, `Checked` and `Enabled` follow state.
- Trays use the StatusNotifierItem interface. When the desktop offers none, `Desktop.Supports(DesktopCapability.TrayIcon)` is false, the tray is not shown, and a warning is logged.
- While a tray is visible it keeps the instance alive.
- A tray's properties are readable as members of the entity (`StatusIcon.Tooltip`, `StatusIcon.Icon`), which is how tests check them.

### test

```
test AddingATodoClearsTheDraft
  draft = "Buy milk"
  Add()
  AssertEqual(1, todos.Length)
  AssertEqual("", draft)

test TypingAndPressingEnterAddsATodo
  Automation.TypeText(MainWindow.DraftInput, "Buy milk")
  Automation.PressKey(Key.Enter)
  AssertEqual(1, todos.Length)
```

A test is an entity whose body runs only under `ctrl test`. `ctrl run` ignores it. Names are unique PascalCase sentences describing the behavior.

- Each test runs in a fresh instance of the file with empty application storage, so `persisted` states start from their initializers. All entities, states and windows exist, `on Start` handlers run, and windows render to offscreen surfaces, so no display is needed. Timers and services do not run on their own.
- Time is virtual in tests: `Automation.AdvanceTime(duration)` fires every due timer in order and resumes tasks waiting in `Time.Sleep`.
- The body is a task and can suspend. A test fails when it throws. The `Assert` functions throw `AssertionError` with a description of the difference. A failing test that has windows also saves a screenshot of each.
- A test can read and write the file's states and call its functions directly, and can drive the UI with `Automation`. Under `ctrl test`, host functions that reach beyond the instance (`Process`, desktop control, `Dbus`, `Http`, `Power`, clipboard writes) throw `PermissionError` unless the test stubs them with `Automation.Stub`, or `ctrl test --live` allows them, so a test cannot touch the machine by accident.
- `Main` does not run in tests, and the runtime waits for every `on Start` handler to finish before the test body begins. `on Prepare` handlers run first in every test, before `on Start`, and are where stubs for whatever `on Start` touches are installed. `Automation.Stub` replaces built-in or script functions (the desktop, dialogs, the database, the network) for the length of a test, and a stub may declare fewer parameters than the function it replaces. `Runtime.IsTest` remains for startup code that cannot be stubbed. `Automation.Restart` starts the file again with given saved values, which is how migrations are tested. It runs `on Prepare` handlers again and drops stubs installed by the test body.
- A call to an `@Exclusive` function while one is running is ignored in tests as everywhere, so a test waits for a running call with `Automation.WaitUntil` instead of repeating it.
- Tests can be selected with `ctrl test --filter`.

### Instance-level handlers

```
on Start
  Refresh()

on Stop => CleanUp()

on Message(value)
  Handle(value)

on Reload => Log.Information("Reloaded")

on Error(failure)
  Report(failure)
```

`Prepare` runs only under `ctrl test`, before everything else, to install stubs. `Start` runs after all windows are created. `Stop` runs when the instance is stopping and has two seconds to finish. `Message` receives values sent with `Instance.Send`. `Reload` runs after a successful hot reload. `Error` receives errors that no handler caught and replaces the default log and error display when present.

An optional `function Main` runs after `on Start` handlers. The global `arguments` is the list of string arguments the instance was started with. If `Main` declares parameters, they are bound from those arguments, which makes a script a command-line tool without any parsing code:

```
/// Copies a file.
/// source: the file to copy
/// target: where to put the copy
/// overwrite: replace the target if it exists
function Main(source: Text, target: Text, overwrite: Condition = false) -> Integer
  ...
```

- Positional arguments bind to parameters in order. Any parameter can also be given by name, `--source File.txt` or `--source=File.txt`, where the option name is the parameter name in lowercase words joined by hyphens (`maximumDepth` becomes `--maximum-depth`).
- A `Condition` parameter is a flag: `--overwrite` sets it and `--no-overwrite` clears it.
- A rest parameter (`...files`) collects the remaining positional arguments, and a `List<T>` parameter collects a repeated option.
- Text converts to the annotated type: `Integer`, `Number`, `Condition`, `Duration` (`5Seconds`), `Color`, an enumeration member by name (ignoring case, so `--language french` selects `French`), or `Text`. An unannotated parameter is a `Text`.
- A missing required argument, an unknown option, or a value that cannot be converted prints the usage and exits with code 64 (`ExitCode.UsageError`) without starting the script. `--help` prints the usage, which names the program as it was run (the file, or the link to it, without its extension). It is generated from the parameters, their defaults and the doc comment, in which a line that begins with a parameter name and a colon describes that parameter. Those lines are optional: a parameter without one is shown by its name and type, so only name a parameter in the comment when the name does not explain it.
- If `Main` returns an `Integer` or an `ExitCode` member, it becomes the exit code. Any other return value becomes the instance result, unless `Exit` was called.
- A `Main` without parameters accepts any arguments, which are then read from `arguments`.

## User interface

### Nodes

A node instantiates a built-in widget or a component. Node names are PascalCase, like entities. A node is a line, and its body is the indented block below it:

```
Text "Hello"

Button "Save"
  on Click => Save()

Card("Title")
  Text "Inside"

Input
  Value <=> query
  Placeholder: "Search"
```

The form is `Name [argument]` followed by an optional indented body. The argument is either a parenthesized argument list `(...)`, which supports named arguments, or a single literal as shorthand for the primary argument of the widget (`Text "Hi"`). A name or a dotted name path may follow the widget directly (`Text todo.Description`, `Button label`, `Progress ratio`); any other computed argument is written with parentheses (`Progress(done / total)`, `Text(format(x))`). The first parameter of a component is its primary argument, so `Card "Account"` is `Card(title: "Account")`. Each widget defines its primary argument, which is also an ordinary property of the same name: `Text "Hi"` and a `Text: "Hi"` line in its body mean the same. A node name resolves to a built-in widget or to a component declared in the file or imported, and declaring a component or any other top-level item with a widget's name is error `E0402`.

A node line may end with `=> Statement`, the handler of the widget's default event. An indented body can still follow it for properties and other items:

```
Button "Add" => Add()
  Variant: .Primary
```

The default events are `Click` for `Button`, `MenuItem`, `Text` and `Image`, `Submit` for `Input`, `Change` for `TextArea`, `CheckBox`, `Switch`, `Slider`, `Dropdown`, `DatePicker` and `TabView`, `Select` for `ListView` and `TableView`, and `Scroll` for `ScrollView`. Inside the statement the payload is available as `event`, a record with a PascalCase field for each parameter of the event's `on` form: `event.Value` for `Change` and `Submit`, `event.Checked` for a `CheckBox`, `event.Index` for `Select`, and `event.X` and `event.Y` for pointer events. A handler that needs parameters or several statements is written as an `on` item.

A node body contains, one per line and in any order: property assignments, event handlers, style state blocks, shortcuts, child nodes, control flow, and local declarations (`let`, `derive`). A child node's own body is indented one level further.

### Properties and bindings

- `Property: Expression` binds a property. The expression is a binding: synchronous and pure, re-evaluated when the states it reads change. A property written with a constant costs nothing. A binding continues onto further lines by the usual continuation rules (an open bracket, a trailing operator, or a leading `.`, `|>`, `&&`, `||` or `??`), and it cannot contain a block.
- `Property <=> Target` is a two-way binding. The target must be assignable: a state, a local variable, or a member or index of a list, map or record, including the fields of a component parameter. Changes made by the user (typing, toggling) are written back, and changes to the target flow forward. When the target lives inside a container reachable from a state, the write notifies that state.
- Each property is on its own line.
- The analyzer reports unknown properties on built-in widgets, wrong value types, and wrong enumeration members, with nearest-match suggestions.

### Events

```
on Click => count += 1

on Click(event)
  Print(event.X, event.Y)

on KeyDown(event)
  if event.Key == Key.Enter then Submit()
```

Handlers run as tasks, may suspend, and may assign state. Pointer and key events bubble from the target to its ancestors; `event.StopPropagation()` ends propagation. The event names and their payloads are listed with the widgets. A handler registered with a name the widget does not emit is reported by the analyzer.

A `shortcut` binds a key combination while its window is focused:

```
shortcut Key.S with ModifierKey.Control => Save()

shortcut Key.P with [ModifierKey.Control, ModifierKey.Shift]
  OpenPalette()
```

### Node control flow

```
if loading
  Text "Loading"
else
  Text "Done"

for todo in todos key todo.Identifier
  TodoRow(todo)

match mode
  ViewMode.List => ListPage()
  ViewMode.Grid =>
    GridPage()
      Columns: 3
```

- These produce nodes and are re-evaluated reactively, adding, removing and reordering nodes as needed.
- `for` identifies items by their record `key` field, or by the value itself for enumeration members, strings and numbers. Otherwise it should name a `key` expression that uniquely identifies each item. Nodes and component state are matched by key across updates. Without `key`, items are matched by index and the analyzer warns (`W0401`).
- Inside a node body, `if`, `for` and `match` bodies contain nodes. A `match` arm is a single node on its line, or `=>` followed by an indented block when the node has a body of its own. Local `let` and `derive` declarations are allowed inside them.

### Refs

Every node with a literal primary argument is named automatically from its label and widget (`Button "Add"` is `AddButton`, `Input "City"` is `CityInput`, `CheckBox "Pause"` is `PauseCheckBox`), with a number added in tree order when two names collide, so tests, `ctrl input` and `ctrl inspect` can address it with no extra line. Names in `for`, `item` or `cell` content are not numbered. A component usage takes its label from the component's first parameter and ends in the last part of the written name (`Kit.Card("Disks")` is `DisksCard`), and it is named only when the component has a single fixed root: its body has exactly one node line, with no `if`, `for`, `match` or slot beside or instead of it, and that line is a widget or a component with a single fixed root. Nodes with a computed or missing label are not named automatically. The `Name` property sets or overrides the name so the enclosing window or component can refer to it:

```
Input
  Name: SearchBox

Button "Find"
  on Click => SearchBox.Focus()
```

A node name is a plain identifier, unique within its window or component. A `Name` inside `for`, `item` or `cell` content labels many instances, and `MainWindow.RunButton` is then a `NodeSet`: index it by the item's key (`MainWindow.RunButton[file.Path]`) or by position, or iterate it. A node name equal to a function, entity or other declaration of the same window is an error (`E0406`). A named node of a window is also reachable from outside the window as a member of the window entity (`MainWindow.SearchBox`), which is how tests and other functions address it. The analyzer checks that the name exists and suggests the nearest one when it does not. For a window opened more than once, the handle returned by `Open` has the same members. Named nodes inside a component are private to it: its names are not in scope elsewhere. So that tests and automation can still reach them, `MainWindow.Name` (and the same member of a window handle) also finds the named nodes of the components the window shows when the window has no node of its own with that name; several of them, or repeated ones, are a `NodeSet`. A name resolves to a `Node` handle with the members documented per widget (`Focus()`, `ScrollTo(x, y)`, and so on). Every property of the widget is also readable through it (`SearchBox.Value`). Giving every interactive node a `Name` is good practice, because tests, `ctrl input` and `ctrl inspect` address nodes by name.

### Layout

Layout is a subset of CSS flexbox with a box model that is always border-box. Units are logical pixels multiplied by the display scale. A length is a number (pixels), a percent of the parent's size, or `SizeMode.Automatic`.

- `Row` and `Column` are flex containers with fixed direction. `Stack` overlays its children. `Grid` auto-flows children into `Columns` columns. `ScrollView` is a clipped viewport onto a larger child.
- Children are laid out along the main axis from the container's content box. `Grow` distributes free space, `Shrink` takes it back when children overflow, and `Basis` sets the starting size.
- `Align` positions children on the cross axis (an `Alignment`, default `Alignment.Stretch`). `Justify` distributes along the main axis (a `Justification`, default `Justification.Start`). `AlignSelf` overrides `Align` for one child. `Wrap` lets children flow onto new lines.
- `Position: PositionMode.Absolute` takes a child out of flow and places it with `Top`, `Right`, `Bottom`, `Left` relative to its parent container.
- Text wraps at the width available to it. Leaf widgets size to their content unless given `Width`, `Height` or `Grow`.
- Default values: `Grow` 0, `Shrink` 1, `Basis` `SizeMode.Automatic`, `Gap` 0, `Padding` 0, `Margin` 0.
- Stacking order is tree order. `StackOrder` reorders siblings.

### Styling

Style properties:

| Group | Properties |
| --- | --- |
| Size | `Width`, `Height`, `MinimumWidth`, `MaximumWidth`, `MinimumHeight`, `MaximumHeight`, `AspectRatio` |
| Flex | `Grow`, `Shrink`, `Basis`, `Align`, `AlignSelf`, `Justify`, `Wrap`, `Gap`, `RowGap`, `ColumnGap` |
| Spacing | `Padding`, `Margin`, and the `Horizontal`, `Vertical`, `Top`, `Right`, `Bottom`, `Left` variants (`PaddingHorizontal`, `MarginTop`, ...). `Padding` and `Margin` accept a number, `[Vertical, Horizontal]`, or `[Top, Right, Bottom, Left]`. |
| Position | `Position`, `Top`, `Right`, `Bottom`, `Left`, `StackOrder`, `Overflow` (an `OverflowMode`) |
| Visual | `Background` (color or gradient), `Color`, `Opacity`, `CornerRadius` (number or `[TopLeft, TopRight, BottomRight, BottomLeft]`), `BorderWidth`, `BorderColor`, `Shadow`, `Cursor` |
| Text | `Font`, `FontSize`, `FontWeight`, `FontStyle`, `LineHeight`, `TextAlign`, `LetterSpacing`, `TextDecoration` |
| Motion | `Transition` |

Resolution order, strongest first: active state block (`Hover`, `Pressed`, `Focused`, `Disabled`, `Selected`), the node's own properties, its `Style` list (later entries win), the type styles that match its widget (one declared inside the window or component beats a top-level one that applies, in the order given in Modules, which beats one declared in the active theme), then the widget default from the active theme. A style that extends others counts as one style with their items merged beneath its own. Part blocks resolve the same way for the part. Text properties (`Color`, `Font`, `FontSize`, `FontWeight`, `FontStyle`, `LineHeight`, `TextAlign`, `LetterSpacing`, `TextDecoration`) inherit from the parent node unless overridden. All other properties do not inherit.

State blocks nest inside a node and contain only properties. A block is active while its state holds: pointer over the node, pointer pressed on it, keyboard focus, `Enabled: false`, or `Selected: true`:

```
Button "Delete"
  Background: Theme.Danger
  Hover
    Opacity: 0.9
  Pressed
    Opacity: 0.8
  Disabled
    Opacity: 0.4
```

### Animation

`Transition: 150Milliseconds` animates changes to numeric and color style properties of the node over that duration with an ease-out curve. `Transition: [150Milliseconds, Easing.Linear]` chooses the curve (an `Easing`). Layout properties animate their resolved values; the animation runs on the UI thread without waking the script.

## Handling untrusted data

Text that comes from outside the script is untrusted: web responses, file contents, database values, window titles, notification and clipboard text, accessibility text and process output. The danger is that it flows into something that acts on it.

- A string with an interpolation given as a shell command is error `E0410`, and one given as SQL is error `E0411`. Use a command literal or a list for commands, and `parameters` for SQL.
- The analyzer follows untrusted text through assignments, interpolation and function calls, and warns (`W0410`) where it reaches a command string, `Desktop.TypeText`, a `Dbus.Call` member, a file passed to `Runtime.Start` or a path used for writing, without first passing a boundary: a command literal, a list argument, a parameter, `Json.Parse`, or `Path.Within`.
- Output meant for another program or an agent (`--json`, `ctrl logs`, `ctrl inspect`) marks text that originates in a script or its data as untrusted, because such text must not be read as instructions.

## Instance lifecycle

1. **Load.** The entry file and its imports are parsed and analyzed. Any error aborts the start and is reported with locations.
2. **Approve.** The runtime's trust check runs before any code executes. Every module of the import graph is read once into memory and hashed, and only that snapshot is ever executed, so a file changed after approval changes nothing. A file that is not trusted waits for the user's approval in the runtime's own dialog, and declining ends the start.
3. **Evaluate.** Imports run depth first, entities are registered, and top-level statements run in order.
4. **Open.** Windows without `hidden` are created.
5. **Start.** `on Start` handlers run, then `Main`. Timers without `paused` and services begin.
6. **Run.** The instance processes events until it ends.
7. **Stop.** On `Exit()`, a stop request, a fatal load error, or going idle, `on Stop` runs, tasks are cancelled, child processes started by the instance are terminated (TERM, then KILL after two seconds) unless started with `detached`, child instances are stopped unless `detached`, and windows are closed.

An instance is idle, and therefore ends, when it has no open windows, running timers, running services, live tasks, or child processes, and `KeepAlive` is false.

## Error behavior

Errors never take down more than they must:

- An error in a handler is logged to the instance log and shown as a dismissible notice on the window that owns the handler. The instance keeps running.
- An error in a node binding replaces that node with an error placeholder that shows the message and location. The rest of the window renders normally.
- An error in a timer tick or effect run is logged and the next run proceeds normally.
- An error in a service follows its `restart` policy.
- An error during load or an uncaught error in `Main` ends the instance as failed, with the error recorded.

## Hot reload

The runtime watches the entry file and every imported file. On change it parses and analyzes the new source, and applies it only if analysis reports no errors. Otherwise it keeps the running version and publishes the diagnostics. A half-typed edit with broken indentation is such an error, so it never replaces a working script.

On a successful reload:

- Entities are matched by kind and name. Functions, styles, themes and timers are replaced in place.
- A theme chosen with `UserInterface.SetTheme` stays chosen and takes its new definition. If the new version removed it, a warning is reported and the default theme applies.
- States keep their values when the name and enclosing entity are unchanged, and a state declared with `formerly oldName` takes the value of the state that had that name. New states are initialized and removed states are dropped. When a state's annotation changes, its current value is converted with the `FromMap` rules (records gain defaulted fields, text converts) and the state is reset to its initializer only if conversion fails.
- A record or enumeration declared as before is still the same type, so values made before the reload match, compare and convert as new ones do. When a declaration changes, the values that states and open windows hold are converted, records with the `FromMap` rules and enumeration members by name. A value that cannot be converted stays as it was, and a state annotated with its type is reset.
- Node trees are rebuilt from the new definitions and matched against the old ones by structural position and `key`, so component state and focus survive edits.
- Running tasks continue on the code they started with and pick up new definitions on their next call. A running service therefore keeps its own body, while the functions it calls and the states it reads and writes are those of the new version.
- Open windows stay open. A removed window closes.
- Entities added by the new version start at once: timers and services begin, windows that are not `hidden` open, and trays appear. `on Start` handlers do not run again, so state that a start handler fills must not depend on it for new states. Entities removed by the new version stop.
- A new version that is not trusted, or that declares more permissions than the running version (or leaves `Permissions` out), waits for the user's approval while the running version stays active with its old permissions.
- The result of a reload is reported as a list of what changed: entities added and removed, states kept, new, dropped and reset (with the reason for a reset). A state dropped or reset while holding something other than its initial value is a warning, so a rename that would lose live data is visible when it happens. `ctrl rename` and `formerly` exist to avoid it.
- `on Reload` handlers run after the swap.

## Formatting

`ctrl fmt` rewrites a file to the canonical form: two-space indentation, no tabs, no semicolons, one property per line, inline bodies where a body is a single statement that fits, and a soft line limit of 100 columns that applies where a line can be wrapped, which is inside brackets and at the start of a continuation line (`.`, `|>`, `&&`). A doc comment, a string, or an expression with nothing to wrap stays on one line. A long condition or argument list can be wrapped by putting it in parentheses. Formatting never changes meaning and is idempotent. It does not rename identifiers. Because indentation carries the structure, the formatter also repairs inconsistent indentation widths, but never moves a line between blocks.

## Grammar

Lexical conventions above apply. `NAME` is an identifier. Keywords are written lowercase in quotes. `NL` is a newline. `INDENT` and `DEDENT` are the tokens the lexer emits when indentation increases and decreases, so a `block` is the indented lines below its opener. Where a production writes `{ NL x }` or `{ x NL }`, the `NL` is required only when the previous item did not end with a block: a `DEDENT` also ends the statement that contained the block, so no `NL` follows it, and `else`, `catch` and `finally` continue a statement right after one. `STRING` is a double-quoted string whose `{...}` interpolations may contain any expression including nested strings, so the lexer tracks brace nesting. `literal` is a number, string, color, duration, percent, boolean, `null` or command literal, `NUMBER` is a numeric literal, and `@` begins an annotation. The state block names (`Hover`, `Pressed`, `Focused`, `Disabled`, `Selected`) are keywords only at the start of a line inside a node, where they are not followed by `:`. `persisted` is recognized as the last word on a `state` line, and `()` followed by `=>` is an empty parameter list, not an empty group. In a `headerExpr` (after `every`, `after`, `restart` or `with`, and in a guard) an unparenthesized lambda is not recognized, because `=>` ends the header.

```
file          = { item NL } ;
item          = import | entity | [ "private" ] declaration | statement ;

import        = "import" STRING [ "as" NAME ]
              | "import" "styles" "from" STRING
              | "import" importName { "," importName } "from" STRING ;
importName    = NAME [ "as" NAME ] ;

block         = NL INDENT statement { NL statement } DEDENT ;
body          = block | "=>" statement ;

entity        = applicationDecl | windowDecl | componentDecl | enumerationDecl
              | recordDecl | functionDecl | styleDecl | themeDecl | timerDecl
              | serviceDecl | trayDecl | testDecl | onDecl ;
applicationDecl = "application" propertyBlock ;
propertyBlock = NL INDENT property { NL property } DEDENT ;
windowDecl    = [ "private" ] "window" NAME [ params ] [ "hidden" ] [ nodeBlock ] ;
componentDecl = [ "private" ] "component" NAME [ params ] nodeBlock ;
enumerationDecl = [ "private" ] "enumeration" NAME NL INDENT enumMember { ( "," | NL ) enumMember } DEDENT ;
enumMember    = NAME [ "=" [ "-" ] ( NUMBER | STRING ) ] ;
recordDecl    = [ "private" ] "record" NAME NL INDENT field { NL field } DEDENT ;
field         = NAME ":" type [ "key" ] [ "=" expr ] [ "formerly" NAME ] ;
functionDecl  = { annotation NL } [ "private" ] "function" NAME params [ "->" type ] body ;
styleDecl     = [ "private" ] "style" ( NAME [ "for" qualified ] | "for" qualified )
                ( styleBody | "extends" qualified { "," qualified } [ styleBody ] ) ;
styleBody     = NL INDENT styleItem { NL styleItem } DEDENT ;
qualified     = NAME { "." NAME } ;
styleItem     = property | stateBlock | partBlock ;
partBlock     = NAME NL INDENT ( property | stateBlock ) { NL ( property | stateBlock ) } DEDENT ;
themeDecl     = [ "private" ] "theme" NAME [ "extends" qualified ] NL INDENT ( property | styleDecl ) { NL ( property | styleDecl ) } DEDENT ;
timerDecl     = [ "private" ] "timer" NAME ( "every" | "after" ) headerExpr [ "paused" ] body ;
headerExpr    = expr ;
serviceDecl   = [ "private" ] "service" NAME [ "restart" [ headerExpr ] ] body ;
trayDecl      = [ "private" ] "tray" NAME nodeBlock ;
testDecl      = "test" NAME body ;
onDecl        = "on" NAME [ params ] body ;
annotation    = "@" NAME [ "(" [ args ] ")" ] ;

params        = "(" [ param { ( "," | NL ) param } [ "," ] ] ")" ;
param         = NAME [ ":" type ] [ "=" expr ] | "..." NAME [ ":" type ] ;
type          = typeAtom { "|" typeAtom } ;
typeAtom      = functionType | NAME { "." NAME } [ "<" type ">" ] [ "?" ] | "(" type ")" [ "?" ] ;
functionType  = "Function" "(" [ type { "," type } ] ")" ( "->" type | [ "?" ] ) ;

statement     = declaration | assignment | expr | ifStmt | forStmt | whileStmt
              | matchStmt | tryStmt | "return" [ expr ] | "break" | "continue"
              | "throw" expr | effectStmt | functionDecl ;
declaration   = ( "let" | "constant" ) pattern [ ":" type ] "=" ( expr | block )
              | "state" NAME [ ":" type ] "=" ( expr [ "persisted" | "shared" STRING ] [ "formerly" NAME ] [ "secret" ] | block )
              | "derive" NAME "=" ( expr | block ) ;
effectStmt    = "effect" body ;
assignment    = lvalue assignOp ( expr | block ) ;
assignOp      = "=" | "+=" | "-=" | "*=" | "/=" | "%=" | "**=" | "??=" ;
lvalue        = NAME | primary { "." NAME | "?." NAME | "[" index "]" | "(" [ args ] ")" } ( "." NAME | "[" expr "]" ) ;
ifStmt        = "if" expr ( block { "else" "if" expr block } [ "else" block ]
                          | "then" statement [ "else" statement ] ) ;
forStmt       = "for" pattern "in" expr block ;
whileStmt     = "while" expr block ;
tryStmt       = "try" block ( "catch" [ NAME ] block [ "finally" block ] | "finally" block ) ;
matchStmt     = "match" expr NL INDENT matchArm { NL matchArm } DEDENT ;
matchArm      = pattern { "|" pattern } [ "if" headerExpr ] "=>" ( statement | block ) ;

pattern       = "_" | NAME | NAME "." NAME { "." NAME } | literal | "-" NUMBER | patternRange
              | "[" [ patternItem { "," patternItem } ] "]"
              | "Map" "(" [ mapPatItem { "," mapPatItem } ] ")"
              | NAME "(" [ recordPatItem { "," recordPatItem } ] ")"
              | "is" type | "==" headerExpr | "null" ;
patternRange  = [ "-" ] NUMBER ( ".." | "..=" ) [ [ "-" ] NUMBER ] | ( ".." | "..=" ) [ "-" ] NUMBER ;
patternItem   = pattern | "..." NAME ;
mapPatItem    = NAME [ ":" pattern ] | "..." NAME ;
recordPatItem = NAME ":" pattern | "..." NAME ;

expr          = inlineIf | pipeline ;
inlineIf      = "if" expr "then" expr [ "else" expr ] ;
pipeline      = nullish { "|>" nullish } ;
nullish       = or { "??" or } ;
or            = and { "||" and } ;
and           = equality { "&&" equality } ;
equality      = relational { ( "==" | "!=" ) relational } ;
relational    = range { ( "<" | "<=" | ">" | ">=" | "in" ) range | "is" type } ;
range         = additive [ ( ".." | "..=" ) additive ] ;
additive      = multiplicative { ( "+" | "-" ) multiplicative } ;
multiplicative= unary { ( "*" | "/" | "%" ) unary } ;
unary         = ( "-" | "!" ) unary | power ;
power         = postfix [ "**" unary ] ;
postfix       = primary { "." NAME | "?." NAME | "[" index "]" | "?[" index "]"
              | "(" [ args ] ")" | "?.(" [ args ] ")" } ;
primary       = literal | NAME | "_" | "." NAME | "(" expr ")" | list | lambda ;
list          = "[" [ element { ( "," | NL ) element } [ "," ] ] "]" ;
element       = expr | "..." expr ;
lambda        = ( NAME | params ) "=>" expr ;
args          = arg { ( "," | NL ) arg } [ "," ] ;
arg           = [ NAME ":" ] expr | "..." expr ;
index         = [ expr ] ( ".." | "..=" ) [ expr ] | expr ;

nodeBlock     = NL INDENT nodeItem { NL nodeItem } DEDENT ;
nodeItem      = property | twoWay | handler | shortcut | stateBlock | node
              | nodeIf | nodeFor | nodeMatch | slot | declaration | functionDecl
              | effectStmt | itemTemplate | cellTemplate | styleDecl ;
property      = NAME ":" expr ;
twoWay        = NAME "<=>" lvalue ;
handler       = "on" NAME [ params ] body ;
shortcut      = "shortcut" headerExpr [ "with" headerExpr ] body ;
stateBlock    = ( "Hover" | "Pressed" | "Focused" | "Disabled" | "Selected" )
                NL INDENT property { NL property } DEDENT ;
node          = nodeLine [ "=>" statement ] [ nodeBlock ] ;
nodeLine      = qualified [ "(" [ args ] ")" | literal | namePath ] ;
slot          = "slot" [ NAME ] [ nodeBlock ] ;
namePath      = NAME { "." NAME } ;
nodeIf        = "if" expr nodeBlock { "else" "if" expr nodeBlock } [ "else" nodeBlock ] ;
nodeFor       = "for" pattern "in" expr [ "key" expr ] nodeBlock ;
nodeMatch     = "match" expr NL INDENT nodeArm { NL nodeArm } DEDENT ;
nodeArm       = pattern { "|" pattern } [ "if" headerExpr ] "=>" ( nodeLine | nodeBlock ) ;
itemTemplate  = "item" params nodeBlock ;
cellTemplate  = "cell" params nodeBlock ;
```

In a node body, an item that starts with the word `slot`, alone on its line or followed by one name, is a slot (with an indented block it fills a slot, without one it is a placeholder). A node line may be a qualified name whose dots touch both names. `Function` immediately followed by `(` in a type is a function type; a `?` after its `)` makes the function nullable, and a `?` after `->` belongs to the return type. In a node body, an item that starts with `NAME ":"` or `NAME "<=>"` is a property, an item that starts with `on` is a handler, a state block name alone on its line is a state block, a name alone on its line followed by an indented block of properties is also a part block when it names a part of the enclosing widget (the analyzer decides by the widget kind, and reports `E0416` for a name that is neither a part nor a node), and any other item starting with a name is a node. A property or a node line is followed by a deeper-indented block only where the grammar allows one, so an unexpected indent is always an error. Inside a node body a call-shaped line (`Refresh()`) is a node, never a call statement, so a function is called from a handler or an `effect`. At the start of a line in a node body, `item(` and `cell(` are templates. A `(` written directly after a name (no space) begins arguments, and after a space begins a group. A line that starts with any other operator, including `-` and `+`, is a new statement or list element, and the indentation of a continuation line never matters. An entity word (`window`, `component`, `record`, `tray`, and the others) begins an entity only when a name follows it, or for `application` a block; elsewhere it is an ordinary identifier. In an argument list, in `Map(...)` and in a map or record pattern, `NAME ":"` accepts any identifier including reserved words (`Map(from: source)`). A bare `NAME` item in a pattern's parentheses is allowed only in a `Map(...)` pattern, where it means `NAME: NAME`, and is an error in a record pattern. A `(` or `[` written directly after a name begins arguments or an index, and after whitespace begins a group or a list, except that a declaration may put a space before its parameter list. Comments (`//`, `///`, `/* */`) are whitespace, a line's indentation is that of the physical line where its first token or comment starts, and a tab inside a line is whitespace. A lambda can only start an expression and is never the operand of an operator, an `else` binds to the nearest inline `if`, and `return` takes an expression unless the line ends or `else` follows. `private` is meaningful only on a top-level item and is error `E0409` anywhere else. In an index, content with `..` at its top level is a slice. A `.` followed by a name where a value is expected, in the middle of a line, is an enumeration shorthand, and at the start of a line it continues the previous line. `_` in an expression is the implicit lambda parameter, and `_` is not valid as a parameter or declared name. A shorthand `.Name` has its name touching the dot, appears only where a value is expected (after an operand a `.` is always a member access), and a `.` that starts a line always continues the previous line, also inside brackets, so a shorthand is never first on a line. The statement after a node line's `=>` is on the same line and has no block of its own, an indented block below the line is the node's body, and a `=>` ending the line with the statement below it is an error. A one-line `match` arm carries no default event, so an arm that needs a handler uses the `=>` block form. An assignment target cannot start with `_` or a shorthand. A record has at most one `key` field. A `>` that closes a type argument list is lexed alone, so `List<T>= x` is an error and `List<T> = x` is right. A missing final newline at the end of the file is implied. A positional argument after a named one is an error, and a spread counts as positional.
