# Bytecode

Function and lambda bodies run as bytecode on a register machine. The tree walking evaluator stays the definition of the language: it runs the module top level and everything the compiler leaves to it, and both have to behave the same, which the parity tests check by running scripts both ways.

## Compiling

A body is compiled the first time its function is called, and the result depends on the syntax only, so every closure of a declaration shares it. Nothing is cached between runs, in memory or on disk: compiling is a small part of loading a program, and cached files would need invalidation and trust checks of their own.

A local lives in a register unless something outside the bytecode has to see it by name (a lambda, a nested function or an interpreted statement). Such a name is captured: it becomes a variable in a real scope, kept at hand in a cell. A name found to be captured after it was given a register makes the compiler start over with a cell for it, until the set stops growing.

## Registers

A register is a 16 byte slot. An integer, a number or a condition is held in the slot itself as bits, so arithmetic, comparisons, loop counters and the results of calls between script functions allocate nothing, and every other value is held by reference. A value is boxed into its value object only where it leaves the registers: when it is stored in a map or record, passed to a built-in function or the interpreter, or returned from the outermost call. List items and captured variables are slots too, so storing into them, reading them back and counting a closure's captured number allocate nothing. The reverse, unboxing, happens as a value comes back. A slot with no value is distinct from one holding `null`, which is how a parameter that was not passed is told from one passed as `null`.

The instructions work on slots directly where both sides are the same kind (integer with integer, number with number, mixed integer and number as numbers, condition with condition) and box the operands for the operations service otherwise, so every error, overflow check and rarer combination has the one definition. A `for` over a closed range counts with a counter instead of making an object for each integer, and a `for` over a list walks it live with a cursor that hands out slots, so both give the loop variable unboxed. List indexing, index assignment, `.Length` on lists and text, and `Add` with one argument on a list are handled by the machine itself, without argument objects or a method lookup. Annotations are checked on the slot as well: an integer passes `Integer`, becomes a number for `Number`, and the text of a failure is only made when there is one.

## What stays interpreted

Rare constructs are handed to the interpreter one statement or expression at a time (`match`, `try`, effects, destructuring `for` patterns, spreads, optional chains, pipes, command literals and most uses of `.Member` shorthand). A `return`, `break` or `continue` inside such a statement comes back to a jump target in the bytecode. A function that declares `state` or `derive`, destructures in `let` or declares a name twice in one block is not compiled at all.

## Running

Calls from one script function to another stay inside the machine without using the native stack, except into functions that carry a policy (`@Exclusive`, `@Queued`, debounce), which are invoked as values. Execution frames are only built when something needs to see them (an error, a built-in, the interpreter), machines are pooled, and running a body is synchronous until something actually suspends. One difference follows from not using the native stack: runaway recursion ends at the call depth limit of 10,000 frames, where the interpreter could run out of stack first.
