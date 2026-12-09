# Language front end

The front end turns source text into a syntax tree and a list of diagnostics. It performs no input or output, references nothing outside the base class library and never throws for bad input: every caller gets a tree (possibly partial) plus diagnostics, so tooling, the loader and the runtime share one parse.

## Flow

`ISourceParser.Parse(source, mode)` runs three steps: the scanner produces raw tokens, the layout pass inserts the block tokens, and the parser builds the tree. Lexical and syntactic diagnostics are collected separately and merged sorted by position. `ISourceParser.IFactory` is the one place the pieces are wired together.

Three parse modes exist. `Module` is a whole file (imports, entities, functions, handlers and statements) and is what the loader, the analyzer and `eval` use. `Nodes` parses a list of node body items and `Statements` a list of statements, for fragments.

## Scanner

The scanner is hand written and records, for every token, facts the later steps need instead of re-deriving them: whether it is the first token of its physical line, the indentation of that line, how many brackets are open before it, whether whitespace precedes it, and any `///` doc comment lines directly above it. Whitespace and comments never become tokens, which is why tooling that needs comments (the formatter, the outliner) recovers them with its own scan.

- A byte order mark and a leading `#!` line are skipped. Only LF and CRLF line endings are accepted.
- A tab in indentation is `E0102`, with a fix that replaces the leading whitespace by two spaces per tab.
- Strings are scanned into parts: literal text and interpolations. An interpolation holds its own token list, which the parser later parses with a nested parser, so `{...}` sees the same grammar as any expression. A newline or comment inside an interpolation is an error. Multi-line and raw strings strip the common indentation, and command literals share the string machinery with their own escapes.
- Numbers, durations, percents and colors are single tokens, so a suffix such as `5Seconds` never reaches the parser as two names.
- Brackets are matched while scanning (`E0106` for an unmatched, mismatched or unclosed one). A brace or semicolon gets `E0101` with the structure the language uses instead.

The first lexical error ends scanning. The tokens before it are kept and the error offset is carried along, so the rest of the pipeline can still produce a useful prefix tree.

## Layout pass

Indentation becomes `NewLine`, `Indent` and `Dedent` tokens in a separate pass over the raw tokens, which keeps the scanner free of block logic and makes the rules testable on their own. Only first-on-line tokens are inspected.

- Inside brackets there are no indent or dedent tokens. A `NewLine` is still emitted between lines so argument lists and list literals can be separated by line breaks, except directly after an opening bracket, before a closing one, or on a continuation.
- A line continues the previous one when the previous token is a binary operator, a comma, a dot, `in` or `is`, or when the line starts with `.`, `?.`, `|>`, `&&`, `||` or `??`. Inside brackets a line after `=>` also continues. A trailing `=>` outside brackets does not, because a block follows.
- Outside brackets the indentation is compared with a stack. A deeper line opens a block (`E0103` is raised by the parser when the previous line cannot open one), a shallower line pops levels and must land on a level that is on the stack (`E0104` otherwise).
- Layout tokens are synthetic with an empty span at the token that caused them. At the end, open blocks are closed and an end of file token is added, at the error offset when lexing stopped early.

## Parser

The parser is recursive descent over the layout tokens, one partial class split by concern (entities, statements, expressions, nodes, patterns, types, literals). Expression precedence is a ladder of methods from the pipeline operator down to postfix member access, call and index.

Context that changes inside brackets is a small saved record: how deep newline skipping applies (inside a group or index, newlines are invisible), how deep header expressions are, and whether a range may omit its end.

- **Lambdas.** `name => body` and `(a, b) => body` are recognized only at the start of an expression and never inside a header (`every`, `after`, `restart`, a `match` pattern or guard), where `=>` ends the expression. A parenthesis is a lambda if its matching close is followed by `=>`, found by a bracket scan rather than backtracking.
- **Implicit parameter.** `_` parses to a placeholder node. The evaluator, not the parser, decides which call argument becomes a lambda.
- **Enumeration shorthand.** `.Name` is a prefix form that must not start a line (a leading dot continues the previous line) and must touch its name.
- **Map arguments.** Inside `Map(...)` a bare name is shorthand for `name: name`; elsewhere positional arguments cannot follow named ones.
- **Contextual words.** Entity keywords (`window`, `timer`, `style` ...) are ordinary names that are only special at the start of a top-level item followed by a name, which is why they stay usable as identifiers. Node bodies dispatch on the first token and its follower: `name:` is a property, `name <=>` a two-way binding, a state block name alone on its line a state block, and anything else a node line.
- **Inline bodies.** `=>` and `then` bodies are a single statement; a nested block inside one is an error.

## Module, style, slot and type forms

- **Qualified names.** Node lines, `style for`, style and theme `extends` keep a dotted name as one string; a node name is qualified only when its dots touch both names, which tells it from a node followed by a name path. Resolving the parts is left to the analyzer and the interpreter.
- **Style requests.** `import styles from "path"` is recognized before the named-import form and produces an import flagged as a request, which binds no names.
- **Style bases.** `extends` takes a comma-separated list of qualified names, and makes the style body optional.
- **Slots.** A node body item starting with `slot` is one record with an optional name and a list of items: an empty list is a placeholder, a block fills a slot. Which uses are valid is decided later.
- **Function types.** `Function` immediately followed by `(` is its own type record (parameter types, optional return type, nullability); plain `Function` stays a named type.
- **Component roots.** One rule here classifies from syntax whether a component has a single fixed root, never has one, or only knows at run time. The analyzer and the UI runtime both use it, each resolving nested component names its own way, so automatic names and root lines are judged alike.

## Syntax records

Every construct is an immutable record deriving from one base that carries a source span, grouped by expressions, statements, nodes, patterns and types. Consumers match on them with pattern matching; nothing mutates a tree. Spans run from the first to the last token of the construct, and doc comment text is stored on the declarations that can carry it.

## Diagnostics

A diagnostic has a stable code (`E` or `W` plus four digits), severity, message, span, an optional hint and zero or more fixes. A fix is a list of text edits over the original text, so tools apply them without understanding the language. The parser owns the `E01xx` syntax codes plus the few semantic habits it can spot cheaply (a misplaced `private`, a second `key` field, the `await`/`async`/`spawn` habit with the replacement named). Analysis codes live in the tooling component.

## Error recovery

Recovery is per top-level item. The first error inside an item throws an internal exception that the root loop turns into a diagnostic, then it skips to the next token that starts a line at indentation zero outside brackets and is not a continuation. Everything parsed before the error stays in the tree. When lexing stopped early, syntactic diagnostics past the lexical error are dropped as consequences. This gives one precise error per broken item and keeps later items checkable, at the cost of not reporting a second error inside the same item.
