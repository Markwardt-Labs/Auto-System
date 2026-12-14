# Reactivity and concurrency

Each instance has one scheduler and one reactive graph. Together they give the language its guarantees: tasks of an instance interleave only at suspension points, and observers only ever see the state after a whole slice.

## Scheduler and slices

The scheduler owns a queue of work items and drains it one item at a time on its own dedicated thread, never two at once. One drained item is a slice. The thread has a 256 MiB stack, because the call depth limit of 10,000 frames needs about 100 MiB of native stack in a release build and about 130 MiB in a debug build (a thread pool thread overflows near call depth 800); the reservation is virtual, so only the pages a script touches cost memory. The thread starts with the first posted work, waits while the queue is empty, ends after a quarter of a second without work or at disposal, and starts again with the next work, so idle or abandoned instances hold no thread and thousands of short-lived instances never accumulate threads. Posting enqueues and wakes or starts the thread when no drain is running; the thread installs a scheduler synchronization context so every `await` inside script code resumes back through the queue instead of on a random thread. That is what makes locks unnecessary: between two awaits the code runs alone.

A slice ends by raising `SliceEnded`, which is the batching hook of the reactive graph. After the queue empties the scheduler checks for idleness (no live tasks, no activities, empty queue) and raises `Idled` once per idle period. `Settle` completes when the queue is drained and is the primitive the virtual clock and the test helpers wait on.

Activities (`KeepAlive`) are tokens that stop an instance from counting as idle even with no task running: an open window, a running timer or service. The instance ends when it is idle with no activity, which is how a script without windows exits when its work is done.

## Tasks

A task handle holds state, result or error, a cancellation source and its position in a tree. A task started from inside another is its child; a detached task has no parent. Cancelling a task cancels its whole subtree, children first. A cancelled task throws `CancelledError` when waited on or read, and a task that failed and was never waited on is reported as a failure of the instance (observed means waited, watched or given a callback). `Task.Start` queues the body so it first runs when the caller suspends or ends; internal callers use an immediate start when already inside a slice.

The combinators are built on a watcher that queues finished tasks. `All` and `Select` cancel the rest on the first failure and rethrow it; `Select` bounds concurrency; `First` returns the first success and cancels the others; `WithTimeout` runs the action and a clock sleep as sibling tasks and cancels the action and everything it started when the sleep wins, then throws `TimeoutError`. Waiting inside a binding or derived value is rejected, because those must not suspend.

Shutdown cancels all root tasks, waits a grace period for them to drain, then abandons what is left, so a script that ignores cancellation cannot keep an instance alive.

Cancellation is delivered as work on the scheduler, so a loop that never suspends would block its own cancellation. While an instance stops, the scheduler is supervised: a slice that runs longer than the patience is interrupted through a flag that the evaluator checks, compiled or interpreted, wherever it checks the task's token, and the flag is cleared when the slice ends, so `on Stop` and `finally` blocks still run. Code of abandoned tasks stays interrupted. Every wait of a shutdown is bounded; a slice stuck inside one built-in cannot be interrupted and is left behind.

## Reactive graph

The graph connects three kinds of node. State cells hold values and notify observers when assigned an unequal value; assigning an equal primitive does nothing, while containers always notify. Derived cells are lazy and cached: they record what they read, recompute only when a dependency's version changed, and report an error by rethrowing it on read. Effects and bindings are the observers at the edge.

Dependency tracking uses an async-local tracking frame. Reads record the source in the current frame; derived cells and bindings run in a pure frame, where writing state or calling suspending functions is a `ValueError` and a cell that is already computing is a `CycleError` naming the loop. Effects run in an impure frame that records reads only until the effect body first suspends, because the frame is closed when the body returns its pending task. `Untrack` runs code in a non-recording frame and `OnCleanup` registers on the owning effect's cleanup scope.

Containers have no cells of their own. A container tracker keeps, for each mutable value reachable from a state, the states that reach it (roots) and its nested containers, and subscribes to their `Changed` events. A mutation marks the container pending; at the next sync point the tracker recomputes children, rewires edges and notifies every owning state. This gives the language's rule that mutating a nested list notifies every state that reaches it, and a sync point runs before computing a derived value and between flush rounds so reads never see stale ownership.

## Batching

Invalidation never runs observers directly. A binding or effect that is invalidated schedules itself in the graph's pending set. The set flushes at the end of the slice (or, if work is scheduled from outside a slice, by posting a flush to the scheduler). A flush runs bindings before effects, each group in creation order, repeating while work keeps getting scheduled; after 100 rounds it reports a cycle and drops the work. A binding refreshes its derived cell and applies the new value only if the cell's version moved, so unchanged values cause no scene update. An effect first checks whether its dependencies really changed, cancels the previous run if still suspended, runs its cleanups, and then runs again as a detached task of the instance.

## Policies, timers and services

All three annotations are applied through function policies. When a program is loaded with the instance's policies, each annotated function is wrapped once, and each wrapper holds the state of one function: `@Exclusive` ignores a call while one runs, `@Queued` runs calls in order, and `@Debounced` cancels the pending call when a new one arrives and sleeps on the injected clock for the delay, so the call returns `null` at once and only the last call of a burst runs. Because the delay goes through the clock, the virtual clock makes debouncing deterministic in tests. A program loaded without policies keeps the annotations as metadata only.

A timer controller owns a loop task that sleeps on the clock and fires ticks as detached tasks; a tick that is still running when the next is due is skipped and counted, not queued. A repeating timer keeps an activity while running; `IsRunning` is a reactive state. A service runner runs its body as a detached task, optionally restarting after failures with a delay, reports each failure through the scheduler, and keeps an activity while running. Both do their state changes inside the slice, posting themselves there when called from elsewhere.

## Virtual clock

Time goes through a clock interface. The virtual clock holds sleepers in a list ordered by due time and arrival, and only moves when told. `Advance` first settles the scheduler, then repeatedly wakes the earliest sleeper within the target, settles again so whatever it triggered runs to completion, and finally sets the time. Timers, debouncing, timeouts and the offscreen platform all use it, which makes time-dependent behavior deterministic in tests and `ctrl test`.
