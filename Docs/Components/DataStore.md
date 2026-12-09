# Data store

The data store is one machine-wide key-value store per runtime. Three features sit on it: the `DataStore` library scripts use to share data, `Storage` (an application's private area) and the `persisted` and `shared` states. Putting them on one engine means a change made through any of them is visible to the others and to every watcher.

## Engine

The engine is a single SQLite file per named runtime, created with user-only permissions under the data folder, in write-ahead mode with a busy timeout. Every call is serialized through one gate and one connection, so the engine itself needs no retry logic. A row holds the key, a JSON text value, a version, the writer name and a modification time.

Versions come from one global counter incremented per write, not per key. That makes versions comparable across keys and is what optimistic concurrency uses: a commit lists the keys it read with the version it saw (or none for an absent key) and the keys it writes. The commit runs in an immediate transaction, re-reads each version, and rolls back with a "not committed" result if any differs; otherwise it applies the writes (a null value deletes) and commits. Only after the commit succeeds are the resulting change events published, so listeners never see a change that was rolled back.

## Access layer

`StoreAccess` sits above the engine and below the library. It validates keys (segments of letters, digits, `.`, `_`, `-` joined by `/`, at most 256 characters, never `..`), serializes values with the JSON format and enforces the 1 MiB value limit. Values are stored as JSON, so enumeration members, colors and durations are written in their external forms and come back as the plain data the type conversion then reads.

- `Update` is read, transform, conditional commit, and retries from the read when another writer won, up to a bound; the transform may suspend, so it can call other functions.
- `Transaction` runs a function with an async-local transaction object. Inside it reads are recorded with their versions, writes are buffered, reads see the transaction's own writes, and listings overlay the buffered writes. At the end it commits all reads and writes at once, retrying the whole function when the commit is rejected. Nested transactions join the outer one.
- Library handles such as collections are only a key prefix; a collection adds values under generated keys, so ordering by insertion uses the row id.

## Change feed

The feed is an in-process publish and subscribe keyed by key prefix. Each committed write becomes an event with the key, the kind (set or removed), the JSON and the writer. Handlers run synchronously on the publisher, so subscribers must be cheap: the script-facing `Watch` and the state watchers copy into an unbounded channel that the owning instance drains as a stream, which keeps a slow instance from blocking writers. All instances of a runtime share the feed, so a write in one instance reaches the others without polling, and an instance does not need to watch the file.

## State store

`persisted` and `shared` states reach the store through a per-instance state store. Its design choices:

- **Persisted** states are saved under the application's own area. Saves are batched: the latest value per key is held in memory and written after a short window, and the pending writes are flushed when the instance stops, so rapid changes cost one write.
- **Shared** states use their literal key and are written immediately, and a watcher subscribed to that key feeds changes from other instances back into the state. Restoring through the watcher does not raise the state's own change notification, so the write does not bounce back to the store.
- Loading prefers a value still waiting to be written, then the stored one, then the stored value of the `formerly` key, which is how a renamed state keeps its data.
- A stored value that cannot be converted to the declared type is not discarded: it is saved under a rejected area with the reason and time, the state falls back to its initializer, and the rejection is reported so the author can recover or reset it.
- `secret` states are never stored.

## Namespaces and claims

Keys are partitioned by prefix, which is what the permission gate scopes. Everything under `app/<application>/` belongs to one application: `state/` for persisted states, `rejected/` for values that failed conversion, `storage/` for the `Storage` library, and `owner` for the claim. Any other key is shared. A script reaches its own `app/` area without declaring anything, reaches other applications' areas only if its `StorePaths` name them, and reaches shared keys subject to `StorePaths` and the `ReadStore` and `WriteStore` permissions.

The application name is normalized into a safe storage name, and an application claims it with an atomic update of the owner key. A second file claiming the same name is refused unless both declare shared storage, so two unrelated scripts cannot silently read each other's private data by choosing the same name.
