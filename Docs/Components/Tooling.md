# Tooling

Tooling is everything that works on source text without running it: the analyzer, fixer, formatter, the query and edit commands (`outline`, `show`, `usages`, `rename`, `edit`) and the renderers that print their results. It sits on the language front end only, so it runs without a runtime, and the runtime reuses the analyzer for its own start-up check.

## Parsed source

Tooling shares one wrapper over the front end. It parses a text, keeps the real tokens without layout tokens, recovers comments with a separate scanner (the parser discards them) and offers position helpers: the token at an offset, the extent of a logical line, and the true end of a node, because some node spans stop before their last token. Everything that edits text, formats or reports ranges goes through these helpers rather than trusting raw spans.

## Analyzer

The analyzer loads the entry file and its import graph (through the same import resolver as the loader, with optional text overlays so an editor buffer or the runtime's snapshot can stand in for disk), reports unreadable imports and cycles, then checks each module that parsed.

A module checker is one partial class split by concern (declarations, statements, expressions, calls, members, nodes, patterns, types, entities, effects, casing). A single pass declares top-level names and signatures, resolves every use of every name by scope, infers types where it can prove them and reports the catalogue. The same pass records declarations and references, which is why the query tools need no second analysis. Types are inferred conservatively: anything unprovable is an unknown type that accepts and is accepted by everything, so the analyzer prefers silence to false errors.

Several facts the registry cannot supply come from catalogs written for the analyzer: the widgets with their properties and events, the reserved words, documented namespaces and types, which calls suspend, and which built-in calls need which permission or return untrusted data. Protected names are derived from the registry.

Beyond name and type resolution it checks qualified names through module aliases, calls through function-typed names and functions passed where a function type is expected, style bases (kind, cycles, widget restrictions and inherited parts), slot declarations and fillings, `Ask` and `Close` on windows, and the lines a component usage applies to its root. Node symbols follow the runtime's naming, using the shared component root rule, and a window member can also resolve to a node of a component the window shows.

Cross-function facts need iteration. Whether a function is impure (writes state, suspends) or tainted (returns untrusted text) depends on what it calls, so the checker is first run silently over all modules until these sets stop growing (at most eight rounds) and then once more with reporting on. The same pass collects permission needs per call, which become a permission report. When the application declares permissions, a call that needs an undeclared one is a warning with the permission to add, and the report is also what the approval dialog shows.

### Code catalogue

Codes are stable strings that tools and agents key on. The ranges follow the kind of problem:

- `E01xx` syntax and layout (produced by the front end), plus `W0101` for casing.
- `E02xx` names and members: unknown names, duplicates, unknown members and fields, bad arguments, assignment to constants.
- `E03xx` types and purity: type mismatch (including a string where an enumeration member is expected), conditions that are not a Condition, mixed operand types, a binding or derived value that writes or suspends.
- `E04xx` declarations and structure: bad imports, protected names, duplicate top-level names, node name collisions, misplaced `persisted` and `state`, shell and SQL interpolation, secret states that are persisted, unresolved shorthand, bad implicit parameter, bad styles and parts, conflicting shared keys, bad style bases (`E0420`), bad slots (`E0421`) and components that always contain themselves (`E0422`, found by following the components each one creates outside `if`, `for`, `match`, templates and other components' slots; imports cannot be circular, so such a loop is always within one module). `W04xx` covers missing keys, unreachable code, non-exhaustive matches, missing returns, untrusted data reaching a sensitive call and missing permissions.

Diagnostics carry a fix when exactly one repair is unambiguous (rename to the single near name, replace tabs, correct casing).

## Fixer

The fixer repeatedly analyzes a text and applies the single fix of each diagnostic that has one. Within a round it keeps only fixes whose edits do not overlap, applies them atomically, re-analyzes, and stops when nothing applies, when a round makes no change, when it would add syntax errors, or after ten rounds. It returns the final text, what was applied and what remains.

## Formatter

The formatter prints a tree as layout documents and a printer chooses the layout: text, spaces or breaks inside groups that are flat when they fit in 100 columns and broken otherwise, indentation of two spaces, and a choice node that can keep the head of a construct on its line and break only its tail. Comments and blank lines are woven back from the original positions.

Formatting is guarded twice. A file with syntax errors is left alone, and after formatting the result is parsed again and compared structurally with the original tree and for identical comments; if either differs, the original is returned with an error rather than risking a change in meaning. This makes the formatter safe to run automatically and idempotent over the examples.

## Query and edit tools

All query tools resolve names through the analyzer's symbol table, never by text search, so they are scope aware. `outline` lists entities with parameters, fields, doc comments, line ranges and named nodes. `show` prints one entity or named node subtree by name or path. `usages` and `rename` find references in a file and in every file that imports it; the importing files are found by scanning the scripts below the nearest folder containing `.git`, or the file's folder. A rename refuses a name collision, a rename that would introduce errors, and overlapping edits, leaves strings and comments alone, and writes all files together or none.

`edit` applies structural operations (replace, insert before or after, delete, set a property) to a copy. The copy is parsed, analyzed and formatted, and the edit is accepted only if it introduces no errors; text edits are validated and applied atomically against the original.

Every command that rewrites files goes through one committer, which keeps each file's mode and follows links, so formatting a command script leaves it executable and linked.

## Renderers

Results are rendered in three formats: human (source lines with carets), compact (one exact line per item, cheap to read and the default when piped) and JSON with camelCase fields. Text that originates in a script or its data is delimited in the human format and marked untrusted in JSON, because an agent reading the output must not obey instructions that a script embedded in a message or comment.
