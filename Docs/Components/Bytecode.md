# Bytecode

Function, lambda and module bodies run as bytecode on a register machine. The tree walking evaluator stays the definition of the language: it runs what the compiler leaves to it and everything when compiling is switched off, and both have to behave the same, which the parity tests check by running scripts both ways.

## Compiling

A body is compiled the first time its function is called (a module top level, when it runs), and the result depends on the syntax only, so every closure of a declaration shares it. Nothing is cached between runs, in memory or on disk: compiling is a small part of loading a program, and cached files would need invalidation and trust checks of their own.

A local lives in a register unless something outside the bytecode has to see it by name (a lambda, a nested function or an interpreted statement). Such a name is captured: it becomes a variable in a real scope, kept at hand in a cell. A name found to be captured after it was given a register makes the compiler start over with a cell for it, until the set stops growing.

## Registers

A register is a 16 byte slot. An integer, a number or a condition is held in the slot itself as bits, so arithmetic, comparisons, loop counters and the results of calls between script functions allocate nothing, and every other value is held by reference. The containers keep slots too: list items, map values, record fields, captured variables and the value of a `state` are all stored unboxed, so reading and writing them from the machine allocates nothing, and a field or a map value is type checked on the slot. A value is boxed into its value object only where it leaves slot storage through the general interface: when it is passed to a built-in function or the interpreter, or returned from the outermost call of a non-callback entry point. The reverse, unboxing, happens as a value comes back. A slot with no value is distinct from one holding `null`, which is how a parameter that was not passed is told from one passed as `null`.

Callbacks of the list and map libraries (`Select`, `Where`, `Aggregate`, `Any`, `All`, `Find`, `FindIndex`, `ForEach`, `Sum`, `SelectValues`) are called through a slot entry point: the item and index go into the callee's registers and the result comes back as a slot, so a script callback over a list of numbers allocates nothing per item. A callee with a policy, a stub or a rest parameter, or a callback that is not a script function, takes the general path with boxed arguments.

A call to a synchronous built-in with positional arguments binds them straight from the registers into slots, and the typed accessors (`Integer`, `Number`, `Condition`, `IsNull`) read the slots without boxing. A built-in registered with a slot body (`FunctionSlot`, `MethodSlot`: the numeric `Math` functions, `IndexOf`, `Contains` and `Remove` on lists, `ContainsKey` and `Get` on maps, the `Set` tests and the `Text` searches) also returns an integer, number or condition without boxing it. Any other built-in is called through its value-returning body and its result is unboxed into the register. A call with named arguments, a spread, a suspending built-in or a stubbed one takes the general path with boxed argument lists.

A script function called with fewer positional arguments than parameters (the rest having defaults) or with named arguments is bound in the registers as well, so only a call that has a rest parameter or an error to report builds argument lists.

The instructions work on slots directly where both sides are the same kind (integer with integer, number with number, mixed integer and number as numbers, condition with condition) and box the operands for the operations service otherwise, so every error, overflow check and rarer combination has the one definition. A `for` over a closed range counts with a counter instead of making an object for each integer, and a `for` over a list walks it live with a cursor that hands out slots, so both give the loop variable unboxed. List and map indexing, record field reads and writes (by member or by text index), constructing a record with every field given, `.Length` on lists and text, and `Add` with one argument on a list are handled by the machine itself, without argument objects or a method lookup. Annotations are checked on the slot as well: an integer passes `Integer`, becomes a number for `Number`, and the text of a failure is only made when there is one.

## What is compiled

Everything a body can contain is compiled, including `match` and destructuring (`let`, `for`, parameters), `try` with `catch` and `finally`, optional chains, pipes, spreads, command literals, default parameter values and `.Member` enumeration shorthand. The module top level is compiled the same way, with its names held in cells of the module scope and its function declarations left to the loader.

A `try` is a region of instructions with a catch target and a finally target. A failure inside a region is recovered by the machine: it finds the innermost covering region, drops the activations of the callees that were running, closes the iterators the region opened, restores the scope and stores the error for the handler. A `finally` body is written out again at every exit (fall through, `return`, `break`, `continue`, a failure), and a `return`, `break` or `continue` inside a finally body ends that body.

A pattern is a list of steps run by one instruction, with the plan made at compile time; a mismatch or a destructuring failure reports through the same error text as the interpreter, frames and columns included. Enumeration shorthand does not know its type until run time, so the instruction carries an expectation (a type, a result, a list element, a counterpart in an equality, a parameter, a variable or a field) that the machine resolves when it runs.

A few things are still handed to the interpreter one statement at a time: `state`, `derive` and `effect` declarations (the name is bound to a cell afterwards), patterns that bind a name twice or bind different names in their alternatives, a rest pattern outside a list, assignments to targets that can only be an error, and an implicit lambda whose `_` is bound at run time. A `return`, `break` or `continue` inside such a statement comes back to a jump target in the bytecode.

## Running

Calls from one script function to another stay inside the machine without using the native stack, except into functions that carry a policy (`@Exclusive`, `@Queued`, debounce), which are invoked as values. Execution frames are only built when something needs to see them (an error, a built-in, the interpreter), machines are pooled, and running a body is synchronous until something actually suspends. One difference follows from not using the native stack: runaway recursion ends at the call depth limit of 10,000 frames, where the interpreter could run out of stack first.
