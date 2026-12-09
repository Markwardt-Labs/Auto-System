# Bytecode

Function and lambda bodies run as bytecode on a register machine. The tree walking evaluator stays the definition of the language: it runs the module top level and everything the compiler leaves to it, and both have to behave the same, which the parity tests check by running scripts both ways.

## Compiling

A body is compiled the first time its function is called, and the result depends on the syntax only, so every closure of a declaration shares it. Nothing is written to disk: compiling is a small part of loading a program, and a program kept in a running runtime is cheaper than a cache of files that would need invalidation and trust checks of their own.

A local lives in a register unless something outside the bytecode has to see it by name (a lambda, a nested function or an interpreted statement). Such a name is captured: it becomes a variable in a real scope, kept at hand in a cell. A name found to be captured after it was given a register makes the compiler start over with a cell for it, until the set stops growing.

## What stays interpreted

Rare constructs are handed to the interpreter one statement or expression at a time (`match`, `try`, effects, destructuring `for` patterns, spreads, optional chains, pipes, command literals and most uses of `.Member` shorthand). A `return`, `break` or `continue` inside such a statement comes back to a jump target in the bytecode. A function that declares `state` or `derive`, destructures in `let` or declares a name twice in one block is not compiled at all.

## Running

Calls from one script function to another stay inside the machine without using the native stack, except into functions that carry a policy (`@Exclusive`, `@Queued`, debounce), which are invoked as values. Execution frames are only built when something needs to see them (an error, a built-in, the interpreter), machines are pooled, and running a body is synchronous until something actually suspends. One difference follows from not using the native stack: runaway recursion ends at the call depth limit of 10,000 frames, where the interpreter could run out of stack first.
