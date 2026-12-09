# Interpreter

The interpreter loads a program from disk and evaluates it. It depends on the language front end and on host interfaces only, never on windows. Loading never runs script code. Evaluation walks the syntax records, except for function bodies, which are compiled to bytecode.

## Loading a program

`IProgramLoader.Load` reads the entry file and everything it imports into one in-memory snapshot. Each module is read once, hashed with SHA-256 over its bytes, decoded and parsed from that same text, so the text that was approved by the trust check is the only text that ever runs, even if the file changes on disk meanwhile. Syntax errors in any module abort the load with their diagnostics.

Imports are resolved depth first and recorded in dependency order. The import resolver turns a path into candidate files: relative to the importing file, `~/` from the home folder, `lib:` from the shared library folder (an error when none is configured), with the `.ctrl` extension optional and a folder meaning its `Index.ctrl`. Symbolic links are resolved before comparing paths, a module reached twice is loaded once, and a cycle is reported with the chain of files.

Load options carry what a program needs from its host: the reactive factory, the command line arguments, the library folder, the secret mask, the state store behind `persisted` and `shared`, and an optional state handoff used by hot reload.

Style requests also order the modules whose type styles apply: starting at the entry, each module's requested modules come first in `import styles` order and then the module itself, each listed once where first reached, so later entries win. Qualified names such as `Kit.Card` are looked up by reading the first part from the scope and then only the exports of each module value, so private names stay hidden. The lookup runs in the scope where the name was written.

## Hoisting

Before any code runs, the hoister declares every module's top-level names in its scope: imports first, then enumerations and records (so annotations can refer to them), then functions, entities and the names of variables, states and derived values. This is why top-level declarations can be used before their position in the file. Variables are declared uninitialized; reading one before its declaration has executed is a `ReferenceError`.

Public names are exported, `private` ones are not. A named import binds the exported variable itself (an alias or a whole-module value for `import "x" as m`), so a state imported elsewhere is the same cell. Importing a private name or a missing one fails with a suggestion. Each hoisted declaration also produces a definition object (function, window, component, timer, service, state and so on) that later layers use without re-reading the syntax: the runtime attaches windows and timers from these definitions.

## Initialization and `Main`

`Initialize` evaluates the entry's `application` properties first (with an expected type for `Permissions`, so `.Shell` resolves), then executes each module's statements in dependency order, then creates the module-level effects last so they see fully initialized scopes. It is guarded by a semaphore and runs once.

`RunMain` finds `Main` and binds its parameters from the command line. The binder maps `camelCase` parameter names to `--kebab-case` options, supports `--no-flag` for booleans, `--name=value`, `--` for positional-only, rest parameters and list options, converts text with the same external conversion the data libraries use, and produces usage text for `--help` and for errors. A returned integer or `ExitCode` member becomes the exit code; other values become the result.

## Evaluator

The evaluator runs on `ValueTask`, so a suspension point is just an await and tasks interleave only there. Every call enters an execution frame holding the function name, the current span, the cancellation token and the parent frame; frames form the stack trace attached to an error when it first leaves a frame, and the depth limit (10,000) and the native stack check both raise `StackError`. The native check is a backstop for frames heavier than the scheduler thread's stack budget allows. The current frame travels in an async-local, so it survives awaits.

- **Scopes.** A scope is a short list of variables with a parent, indexed by name once it grows large. A variable knows its kind (let, constant, state, derive, definition, import), and assignment enforces the kind, the annotation and initialization. The global scope resolves built-in namespaces, functions, enumerations and records lazily from the registry.
- **Synchronous evaluation.** Bindings, derived values and record defaults run through `EvaluateSynchronously`, which evaluates normally and then demands the result already be complete; a suspension inside them is a `ValueError`.
- **Control flow** uses a flow value (normal, return, break, continue) returned by statement execution rather than exceptions on the hot path.
- **Reactive declarations** go through the reactive factory: states get cells, derived values get lazy cells, effects get runners. Hot reload offers the cell of a same-named earlier state through the handoff, after converting its value to the new annotation; an unconvertible value is reported and the state restarts from its initializer.

## Expected-type propagation

Evaluation carries an optional expected type downward. It does exactly one thing: resolve `.Member` shorthands. The expected type comes from an annotation, a parameter or return type, the field type of a record, the declared type of an assignment target, or a built-in parameter's type or default (a default that is an enumeration member implies that enumeration). It flows through groups, inline `if` branches, `??`, blocks and list elements, and unions offer all their enumerations as candidates. A shorthand with no expected enumeration is a `ValueError` that names the qualified form.

## Function type boundaries

A function type is checked where a value is bound to it (parameter, annotation, field, return, list element): it must be a function requiring no more parameters than the type passes. Nothing is checked again at call time. The bound value is the function itself, wrapped only when it declares fewer parameters than the type passes or the parameter types are needed to resolve enumeration shorthand; the return type serves as the expected type of a lambda written there.

## Argument binding

Calls resolve to a target (script function, built-in, record constructor or method) that exposes how to invoke it and what type each argument position expects. Arguments are evaluated left to right with those expectations; a pipeline value is prepended as the first positional argument, and spreads expand a list into positionals and a map or record into named arguments. A call argument that contains `_` and is not itself a lambda becomes a one-parameter lambda over the enclosing scope, unless the `_` is already bound there. Binding then fills positional parameters, collects the rest parameter, applies named arguments with duplicate and unknown-name errors that suggest near names, evaluates defaults in the callee scope, and coerces each value to its annotation. Records bind the same way against their fields, with defaults evaluated asynchronously in the declaring scope.

`@Exclusive` and `@Queued` are applied by the function value itself when invoked; the entity and handler machinery above builds on these calls.
