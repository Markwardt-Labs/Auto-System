# Values and the built-in registry

Scripts are dynamically typed, so every runtime fact lives in a small family of value classes, and every built-in function lives in one registry that the evaluator, the analyzer and the documentation generator all read.

## Value model

All values derive from one base class that provides equality, hashing, a one-line description (`Describe`) and a multi-line `Dump` that wraps long containers and guards against cycles. Primitives (null, conditions, integers, numbers, text, durations, percents, colors, bytes, ranges, commands) are immutable. Integers, numbers and conditions are value types as far as running code is concerned: the bytecode machine holds them unboxed in its registers and in the storage of lists, maps, records, variables and state cells (each keeps slots and makes the value object only when read through the general interface), and only makes the value object where a value is handed to a built-in or the interpreter, so object identity of these three is never observable. Equality is structural for data and by identity for handles, errors, functions and tasks.

Containers (lists, maps, sets) are mutable and derive from a base that raises a `Changed` event on every mutation. That event is the only link to reactivity: the reactive graph subscribes to it for containers reachable from a state, so the value layer itself knows nothing about reactive cells. Maps keep insertion order. Records are instances of a record type with ordered, typed fields; script records and built-in records (such as the Xml element and the data store change) are the same class, which is why built-ins can return records scripts pattern match on.

Types are values too. A script type describes an annotation (nullable, union, list or map of an element type, enumeration, record, handle, function and the primitives). It offers two checks with different strictness: `Coerce` for annotated boundaries (parameters, bindings, assignments, returns), which only widens an integer to a number, and `FromExternal` for data that arrives as text or loose JSON (command line, JSON, CSV, storage, form data), which also parses numbers, booleans, durations, colors and enumeration members from text, durations from numbers of milliseconds, and records from maps. Record conversion matches field names ignoring case, underscores and hyphens and honors `formerly` names, which is what lets persisted data survive a rename.

Enumerations are types with members that compare by identity and may carry an integer value (`ExitCode.UsageError`). The built-in enumerations (`ErrorKind`, `Permission`, the widget and style enumerations and so on) are defined once in code and registered into every registry, exactly like script enumerations.

## Errors

A script error is an error value (kind member, message, data, stack trace) wrapped in one exception type. Factory methods exist per kind so library code states the kind it means. Cancellation and `StackError` travel through the same path; a task that was cancelled on request is recorded as cancelled rather than failed. Messages offer near-name suggestions through a shared edit distance helper that also prefers prefix matches.

## Operations

A single operations service implements operators, indexing, member access, method lookup, iteration, conversion and calling. Strictness is decided here: conditions accept only conditions and null, `+` refuses mixed types, a missing map key reads as null while a list index out of range throws. Keeping this in one injected service lets the evaluator and built-in libraries share exact semantics and lets tests substitute it.

## Registry and signatures

The registry holds functions, methods, properties, constants, enumerations and records, indexed by qualified name (`Owner.Name`). A namespace is simply an owner that has static members, so adding a library adds its namespace. Protected names (namespaces, global functions, enumerations, records) are derived from the registry, which is how the analyzer reports declarations that would shadow a built-in.

Each function is registered with a signature string in the language's own notation, for example `Split(separator = null, limit = null)`, `Serialize(value, indentation = null, keyStyle: KeyStyle = KeyStyle.AsWritten)` or `Start(action, ...arguments)`. The signature parser extracts the name and parameters: a type annotation after a colon, a literal default (null, booleans, numbers, strings, durations, `[]`, enumeration members), a trailing `?` for optional, `...` for rest, parameters after a rest becoming named-only, and `**name` for a named collector. One string therefore drives argument binding, default values, expected types for enumeration shorthand, usage and error messages, and generated documentation, so these cannot drift apart. Functions also carry a summary, whether they suspend, and the permission they need, which the analyzer reads for its permission report.

Binding a call produces a bound-arguments view with typed accessors; a wrong type becomes a `TypeError` naming the function and parameter. The view holds the arguments as slots, so reading an integer, number or condition does not box it, and a function can be registered with a body that returns a slot for the same reason. Async functions return a `ValueTask`, and sync functions are wrapped.

## Calling

Callables share one small interface (a name and an invoke method taking arguments and a cancellation token), whether they are script functions, built-ins bound to a receiver, or native callbacks. Arguments are a list of positional values plus named ones (held as slots, and read as objects only on demand), and a callback flag lets library code pass more arguments than the function declares (an item and its index to a callback that takes only the item), with the extras dropped. Event handlers are different: the dispatcher matches event fields to the handler's parameter names, so a handler declares only the fields it needs. Function values wrap a callable, which is what makes built-ins, methods and lambdas interchangeable when passed to `Select`, `Where` and `Task.Start`.

## Pure libraries

The libraries in the core area need no host resources, only injected services for the clock, output and path context, so they run identically in an instance, the analyzer's tests and the command line tools: strings, regular expressions, lists, maps, sets, bytes, colors, durations, math, time, formatting, the data formats (JSON, YAML, TOML, CSV, XML), encoding and hashing, and the path helpers with glob matching. A single composition class registers them in a fixed order.

The data formats share a normalizer used before serializing: enumeration members become their names, colors hex strings, durations milliseconds, records maps, with optional key casing, non-finite numbers rejected and cycles detected. Parsing errors are `ParseError` with line and column data. Time and `Sleep` go through the clock interface so the virtual clock of tests controls them.
