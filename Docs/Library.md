# Library

The built-in functions, namespaces, methods and widgets available to every script without an import. Everything here is registered once in the runtime's built-in registry, and `ctrl docs` generates its output from the same registry, so signatures here and in tooling cannot differ.

Conventions:

- `Name(first, second = default)` shows parameters with defaults. Parameter names are lowerCamelCase, while function, method and property names are PascalCase. A parameter with a default can be passed by position or by name. `...options` in a signature stands for a list of options that are passed by name only and are described below the signature, as in `Process.Run(command, timeout: 5Seconds)`. Named arguments are checked by the analyzer. Parameter names in this document are argument names, not declarations, and because they are lowerCamelCase they never collide with built-in names, which are PascalCase. An unknown function, property, parameter or enumeration member is reported with the nearest real name, and `ctrl fix` applies it, so a near miss such as `ToLower` for `ToLowerCase` costs one command. Built-in records can be constructed like script records, positionally in the order their fields are listed or by field name,, using their PascalCase field names (`DesktopWindow(Title: "Notes", ...)`), which is how tests build fake data. All their fields are required unless a default is shown.
- `T?` means nullable.
- A function marked *suspends* is a suspension point (see the concurrency rules in the language).
- A function marked *needs `X`* throws `PermissionError` when the entry file declares `Permissions` without `X`.
- Results with several parts are **built-in records** (`ProcessResult`, `HttpResponse`, `DiskInformation`, ...). Their fields are listed with the function that returns them, and a misspelled field is caught by the analyzer.
- All names follow the language's naming rule: functions, methods, namespaces, types, widgets, properties, record fields and enumeration members are PascalCase, parameters and values are lowerCamelCase, and every name is spelled out in full. Choices between fixed options are members of the enumerations listed at the end of this document, never strings.
- Data read from outside (Json, Csv, files, databases) keeps its own key spelling, because those keys are data, not script names.

## Globals

| Member | Description |
| --- | --- |
| `Print(...values)` | Writes the values as one line to the instance log and, when a terminal is attached, to its standard output. Use `Print` for a script's output, `Log.*` for diagnostics and `Console.WriteError` for errors. |
| `Dump(value)` | Returns a readable multi-line description of any value, including types, nested records and enumeration members. The first tool to reach for when debugging: `Print(Dump(value))`. Values of `secret` states print as `***`. |
| `TypeOf(value)` | The type name of the value as a string, such as `"Integer"`. Test types with `is`, not by comparing names. |
| `ToText(value)` | Converts to text. Numbers print in shortest round-trip form with `.0` when integral. Lists, maps and records print as `Dump` does on one line. |
| `ToInteger(value, fallback)` | Converts text, a number or a condition to an integer. Numbers truncate toward zero. Throws `ValueError` unless `fallback` is given, in which case it is returned. |
| `ToNumber(value, fallback)` | Same, to a number. Text is read in the invariant culture (`12.5`, never `12,5`), and `NaN` and `Infinity` are rejected like any other bad text. A fallback may be `null`. |
| `Range(end)`, `Range(start, end, step = 1)` | A range for use with `for`; `step` may be negative. Equivalent to `start..end` with a step. |
| `Map(...entries)` | Creates a map from named arguments, `Map(name: "a", count: 2)`, or from a spread of other maps. |
| `Error(kind, message, data = null)` | Creates an error value. `kind` is a member of `ErrorKind` or of any enumeration the script declares. |
| `Assert(condition, message = "Assertion failed")` | Throws `AssertionError` when the condition is not true. |
| `AssertEqual(expected, actual)` | Throws `AssertionError` with a structural description of the difference when the values are not equal. |
| `AssertThrows(kind, action)` | Throws `AssertionError` unless calling the function throws an error of that kind. |
| `Exit(code = ExitCode.Success)` | Stops the instance immediately: the calling task is cancelled at once and no further statements run, `on Stop` handlers and `finally` blocks still run. The code, an `Integer` from 0 to 255 or an `ExitCode` member, becomes the exit code. Windows are closed without running their `Close` handlers; to let the user confirm first, call the window's `Close()` instead. |
| `Retry(action, attempts = 3, delay = 1Second, shouldRetry = null)` | *Suspends.* Calls the function until it returns without throwing, waiting `delay` between attempts, and returns its result. After the last attempt the last error is rethrown. `shouldRetry`, if given, receives each error and returns whether to try again. |
| `LinearGradient(angle, ...stops)` | A linear gradient. Stops are colors, or `[position, color]` with position from 0 to 1. The angle is in degrees. |
| `Untrack(action)` | Runs the function without recording state dependencies and returns its value. |
| `OnCleanup(action)` | Inside an effect, registers a function to run before the next run and on teardown. |
| `arguments` | List of the strings the instance was started with. |
| `Dark`, `Light` | The built-in themes. |
| `Theme` | Reactive object of the active theme's tokens. |
| `thisWindow` | Inside a window's body, the `Window` handle of that window instance. |

## Text

`Length` is a property. Methods:

| Method | Description |
| --- | --- |
| `ToUpperCase()`, `ToLowerCase()` | Case conversion (invariant culture). |
| `Trim()`, `TrimStart()`, `TrimEnd()` | Remove whitespace. |
| `Split(separator = null, limit = null)` | Split into a list. A `null` separator splits on runs of whitespace and never returns empty parts, so `"".Split()` is `[]`. |
| `SplitArguments()` | Splits like a shell would, honoring quotes and backslashes (`a "b c"` becomes `["a", "b c"]`), for passing user-typed arguments to `Process` or `Runtime.Start`. |
| `Lines()` | Split on `\n` or `\r\n`, dropping one trailing empty line. |
| `Characters()` | List of one-scalar strings. |
| `StartsWith(part)`, `EndsWith(part)`, `Contains(part)` | Tests. |
| `IndexOf(part, start = 0)` | Index of the first occurrence, or -1. |
| `Replace(old, new, count = null)` | Replaces all occurrences, or the first `count`. |
| `Repeat(count)` | Repeats the string. |
| `PadStart(width, character = " ")`, `PadEnd(width, character = " ")` | Pad to the width. |
| `ToInteger(fallback)`, `ToNumber(fallback)` | Same as the globals. |
| `ToBytes()` | UTF-8 encoding as `Bytes`. |

Regular expressions use the `RegularExpression` namespace (.NET regular expression syntax). Write patterns and replacements as raw strings (`r"\d{3}"`, `r"${Name}"`), because braces in an ordinary string start an interpolation:

| Function | Description |
| --- | --- |
| `RegularExpression.Test(pattern, text)` | True when the pattern matches anywhere. |
| `RegularExpression.Find(pattern, text)` | First match as a `RegularExpressionMatch` (`Text`, `Index`, `Groups`, `NamedGroups`), or `null`. |
| `RegularExpression.FindAll(pattern, text)` | List of matches. |
| `RegularExpression.Replace(pattern, text, replacement)` | The replacement can use `$1` and `${Name}`. |
| `RegularExpression.Split(pattern, text)` | Split on matches. |

## Lists

`Length` is a property. Mutating methods change the list in place and notify any state that holds it.

| Method | Description |
| --- | --- |
| `Add(...items)` | Appends items. |
| `RemoveLast()` | Removes and returns the last item, or `null` when empty. |
| `Insert(index, item)`, `RemoveAt(index)` | Insert at or remove from an index. `RemoveAt` returns the item. |
| `Remove(item)` | Removes the first equal item. Returns whether it found one. |
| `Clear()`, `AddRange(other)` | Empty the list, or append another list. |
| `Sort(keySelector = null)`, `Reverse()` | In place. The selector is a function returning the sort key. |
| `Sorted(keySelector = null)`, `Reversed()` | Return a new list. `Sorted` is stable, so items with equal keys keep their order. |
| `IndexOf(item)`, `Contains(item)` | -1 and false when absent. Equality is the language's `==`, so `1` and `"1"` are different items. `Remove` and `Distinct` use it too. |
| `Slice(start, end = null)` | New list. Same as indexing with a range. |
| `Select(transform)`, `Where(predicate)`, `SelectMany(transform)` | New lists. Functions receive `(item, index)`. |
| `Aggregate(combine, initial)` | Fold with `combine(accumulated, item)`. |
| `Find(predicate)`, `FindIndex(predicate)` | First match or `null`, or its index or -1. |
| `Any(predicate)`, `All(predicate)` | Predicates over items. |
| `ForEach(action)` | Calls `action(item, index)` for effect. |
| `Join(separator = "")` | Joins items converted with `ToText`. |
| `First()`, `Last()` | Item or `null` when empty. |
| `MaximumBy(keySelector)`, `MinimumBy(keySelector)` | The item with the largest or smallest key, or `null` when empty. The first one wins a tie. |
| `Sum(selector = null)`, `Minimum()`, `Maximum()` | Over numbers or durations, or over the selector's results. `Sum` of an empty list is `0`, and `Minimum` and `Maximum` of an empty list are `null`. |
| `Distinct()` | Removes duplicates, keeping first occurrences. |
| `ToSet()` | A `Set` of the distinct items. |
| `GroupBy(keySelector)` | Map from `ToText(keySelector(item))` to a list of items. |
| `Zip(other)` | List of `[first, second]` pairs, as long as the shorter list. |
| `Take(count)`, `Skip(count)`, `TakeLast(count)`, `SkipLast(count)`, `Chunk(size)`, `Flatten()` | Slicing and flattening helpers. |
| `Clone(deep = false)` | Copy. |

## Maps

`Length` is a property. Methods:

| Method | Description |
| --- | --- |
| `Keys()`, `Values()`, `Entries()` | Lists. `Entries` gives `[key, value]` pairs. |
| `ContainsKey(key)`, `Get(key, default = null)` | Lookup. |
| `Set(key, value)`, `Remove(key)`, `Clear()` | In place. `Remove` returns the old value or `null`. |
| `Update(other)` | Merges the other map into this one in place. |
| `Merge(other)` | Returns a new merged map. |
| `SelectValues(transform)`, `Where(predicate)` | New maps. `Where` calls `predicate(key, value)`. |
| `PickKeys(keys)`, `OmitKeys(keys)` | New maps with only, or without, the listed keys. |
| `Clone(deep = false)` | Copy. |

## Sets

An unordered collection of distinct values, for membership tests and for removing duplicates. `Set(items = [])` creates one, and `List.ToSet()` converts a list. Equality is `==`. Iterating a set follows insertion order.

| Member | Description |
| --- | --- |
| `Length` | Number of items. |
| `Add(...items)`, `Remove(item)`, `Clear()` | In place. `Add` and `Remove` return whether the set changed. |
| `Contains(item)` | Membership test. |
| `Union(other)`, `Intersect(other)`, `Subtract(other)` | New sets. |
| `ToList()` | A list in insertion order. |

## Colors and durations

Color constructors: `Color.FromRgb(red, green, blue, alpha = 1)` with components 0 to 255 and alpha 0 to 1; `Color.FromHsl(hue, saturation, lightness, alpha = 1)` with hue in degrees and the rest 0 to 1.

Color members: `Red`, `Green`, `Blue` (0 to 255), `Alpha` (0 to 1), and methods `WithAlpha(alpha)` (0 to 1), `Lighten(amount)`, `Darken(amount)`, `Mix(other, ratio)`, `ToHexadecimal()`.

Duration members: `ToMilliseconds()`, `ToSeconds()`, `ToMinutes()`, `ToHours()`, `ToDays()`. Durations add, subtract, and scale by numbers (`2 * 150Milliseconds`, `1Second / 4`), and divide by another duration to give a float.

## Math

Constants `Math.Pi`, `Math.Tau`, `Math.Euler`, `Math.Infinity`, `Math.NotANumber`. Functions: `Absolute`, `Sign`, `FloorDivide(dividend, divisor)` (floor division of integers), `Minimum(first, second)`, `Maximum(first, second)`, `Clamp(value, lowest, highest)`, `Floor`, `Ceiling`, `Truncate`, `Round(value, digits = 0)` (an `Integer` when `digits` is 0, otherwise a `Number`), `SquareRoot`, `Power(base, exponent)`, `Exponential`, `Logarithm(value, base = null)`, `Sine`, `Cosine`, `Tangent`, `ArcSine`, `ArcCosine`, `ArcTangent`, `ArcTangent2(y, x)`, `Interpolate(start, end, ratio)`, `IsNotANumber(value)`, `Random()` (0 inclusive to 1 exclusive), `RandomInteger(lowest, highest)` (highest exclusive), `Seed(value)` (makes `Random` sequences reproducible, which tests rely on).

## Time

| Function | Description |
| --- | --- |
| `Time.Now(useUtc = false)` | A `TimeParts` record: `Year`, `Month`, `Day`, `Hour`, `Minute`, `Second`, `Millisecond`, `Weekday` (a `Weekday` member). |
| `Time.Parts(unixMilliseconds, useUtc = false)` | The same breakdown for any instant. |
| `Time.FromParts(year, month, day, hour = 0, minute = 0, second = 0, useUtc = false)` | Unix milliseconds. Months and days are numbered from 1. |
| `Time.UnixMilliseconds()` | Current Unix time in milliseconds. |
| `Time.Today()` | The first instant of the current local day. A binding that reads it updates at local midnight. `Time.Now()` and `Time.UnixMilliseconds()` are snapshots and do not update bindings, so show a ticking clock from a `timer` that assigns a state. |
| `Time.Sleep(duration)` | *Suspends* for the duration. |
| `Time.Monotonic()` | A duration since an arbitrary start, for measuring elapsed time. |
| `Time.Add(unixMilliseconds, span)` | The instant moved by a duration. |
| `Time.Difference(start, end)` | A duration. |
| `Time.Format(unixMilliseconds, format = TimeFormat.DateTime, pattern = null, useUtc = false)` | Formats an instant, given as Unix milliseconds or a `TimeParts` record, with a `TimeFormat`. `Date` is `yyyy-MM-dd`, `Time` is `HH:mm:ss` and `DateTime` joins them with a space, all in 24 hour form and never locale dependent. Locale-aware text comes from the `Format` functions. A .NET custom date pattern given as `pattern` (such as `"yyyy-MM"`, where `MM` is the month and `mm` the minute) overrides it. |
| `Time.Parse(text, format = TimeFormat.Iso8601, pattern = null, useUtc = false)` | Parses to Unix milliseconds, in local time unless `useUtc`. Throws `ParseError` for text that is not a valid date, such as `2026-02-30`. |
| `Time.StartOfDay(unixMilliseconds)`, `Time.StartOfMonth(unixMilliseconds)` | The first instant of the local day or month. |
| `Time.AddMonths(unixMilliseconds, months)` | Moves by whole calendar months, clamping the day (31 January plus one month is the last day of February). |
| `Time.Duration(milliseconds)` | Duration from milliseconds. |

Timers, `Time.Sleep` and the `Time` functions that read the current time use the instance clock. In tests it starts at the real time and moves only with `Automation.AdvanceTime` and while `Automation.WaitUntil` waits.

## Format

Turn values into display text without hand-written arithmetic.

| Function | Example result |
| --- | --- |
| `Format.Bytes(count, decimals = 1)` | `1.5 GB` |
| `Format.Duration(span)` | `2m 5s`, `5m`, `45s`, `1h 2m` (the two largest non-zero units) |
| `Format.Clock(span)` | `25:00`, `1:02:03` (a countdown or stopwatch face) |
| `Format.Number(value, decimals = 0)` | `1,234,567` (digit grouping follows the user's locale) |
| `Format.Percent(ratio, decimals = 0)` | `42%` |
| `Format.Relative(unixMilliseconds)` | `3 minutes ago` |
| `Format.Currency(amount, code = null)` | `$1,234.50`, with the symbol and separators of the currency code (`"EUR"`), or of the user's locale when there is none |

## Data formats

All formats convert between text or files and script values. File helpers *suspend* and need `ReadFiles` or `WriteFiles`. Parse errors throw `ParseError` with line and column.

| Namespace | Functions |
| --- | --- |
| `Json` | `Parse(text)`, `Serialize(value, indentation = null, keyStyle = KeyStyle.AsWritten)`, `ReadFile(path)`, `WriteFile(path, value, indentation = 2, keyStyle = KeyStyle.AsWritten)` |
| `Yaml` | `Parse(text)`, `Serialize(value, keyStyle = KeyStyle.AsWritten)`, `ReadFile(path)`, `WriteFile(path, value, keyStyle = KeyStyle.AsWritten)` |
| `Toml` | `Parse(text)`, `Serialize(value, keyStyle = KeyStyle.AsWritten)`, `ReadFile(path)`, `WriteFile(path, value, keyStyle = KeyStyle.AsWritten)` |
| `Csv` | `Parse(text, delimiter = ",", hasHeader = true)`, `Serialize(rows, delimiter = ",")`, `ReadFile(path, delimiter = ",", hasHeader = true)`, `WriteFile(path, rows, delimiter = ",", columns = null)` |
| `Xml` | `Parse(text)`, `Serialize(element, indentation = 2)`, `ReadFile(path)`, `WriteFile(path, element)`, `FindAll(element, name)` |

- Json, Yaml and Toml produce maps, lists, strings, integers, floats, booleans and `null`. Keys keep the case they have in the text. Integers without a fraction or exponent become `Integer`.
- `Serialize` writes records as objects keyed by field names, enumeration members as their name, colors as `"#rrggbbaa"` strings, durations as milliseconds, and throws `TypeError` for anything else (functions, handles).
- **Key style.** Scripts keep PascalCase field names, but files and services usually do not. `KeyStyle` (`AsWritten`, `LowerCamelCase`, `SnakeCase`, `KebabCase`) rewrites record field names and map keys when serializing, so a record with `Sha256` and `FileSize` fields can be written as `sha256` and `fileSize` or `file_size`. Reading goes the other way through `FromMap`, which already ignores case, underscores and hyphens. `ToMap(keyStyle)` applies the same styles to a record.
- To get typed data, convert the parsed value: `TodoItem.FromMap(Json.Parse(text))` or `TodoItem.FromJson(text)`.
- `Csv.Parse` with a header returns a list of maps keyed by the header cells, with every value a string. Without a header it returns a list of lists. `Csv.Serialize` accepts either shape, taking column names from the keys of the first row unless `columns` lists them, and quotes fields as RFC 4180 describes.
- `Xml.Parse` returns an `XmlElement` record: `Name`, `Attributes` (a map), `Text`, `Children` (a list of `XmlElement`). `Xml.FindAll` returns every descendant with the given element name.

Encoding helpers:

| Function | Description |
| --- | --- |
| `Base64.Encode(value)` | From a string or `Bytes` to a string. |
| `Base64.Decode(text)` | To `Bytes`. |
| `Hash.Compute(value, algorithm = HashAlgorithm.Sha256)` | Lowercase hexadecimal digest of a string or `Bytes`. `algorithm` is a `HashAlgorithm`. |
| `Hash.ComputeFile(path, algorithm = HashAlgorithm.Sha256)` | *Suspends.* Digest of a file. |
| `Uuid.New()` | A random version 4 identifier as a string. |
| `Url.Parse(text)` | A `UrlParts` record: `Scheme`, `Host`, `Port`, `UserName`, `Path`, `Query` (a map), `Fragment`. |
| `Url.Build(parts)` | Text from a `UrlParts` record. |
| `Url.Encode(text)`, `Url.Decode(text)` | Percent encoding of a component. |

`Bytes` members: `Length`, indexing, `Slice(start, end = null)`, `ToText()` (UTF-8), `ToBase64()`. `FileSystem.ReadBytes` and `FileSystem.WriteBytes` read and write them.

## Database

SQLite databases, for data too large or too relational for a Json file.

| Function | Description |
| --- | --- |
| `Database.Open(path)` | *Suspends.* Opens or creates a database file, creating missing parent folders, and returns a `Database` handle. Needs `ReadFiles` and `WriteFiles`. |
| `Database.OpenInMemory()` | Does not suspend. A database that disappears with the instance. |

`Database` handle (all *suspend*; errors throw `DatabaseError` carrying the SQL and the engine's message):

| Method | Description |
| --- | --- |
| `Query(sql, parameters = [], into = null)` | List of maps, one per row, keyed by column name. With `into: Expense` (a record) each row is converted with `FromMap`, so columns match fields ignoring case and text converts to the field types. |
| `QueryOne(sql, parameters = [])` | The first row as a map, or `null`. |
| `Scalar(sql, parameters = [])` | The first column of the first row, or `null`. |
| `Execute(sql, parameters = [])` | Runs a statement and returns the number of affected rows. |
| `LastInsertedKey()` | The key generated by the last insert. |
| `Transaction(action)` | Runs the function in a transaction, committing when it returns and rolling back when it throws. |
| `Close()` | Closes the database. Databases are also closed when the instance stops. |

`parameters` is a list for `?` placeholders or a map for `@Name` placeholders. Values are never spliced into the SQL text, and an interpolated string passed as `sql` is error `E0411`; `Database.Raw(text)` marks text that is deliberately dynamic. The engine runs with an authorizer that refuses `ATTACH`, `DETACH` of files and extension loading, and `VACUUM INTO` follows the `WriteFiles` rules.

## Http

Needs `Network`. All functions *suspend*. Redirects are followed at most 5 times, credentials and cookies are dropped on a redirect to another origin, and a redirect from HTTPS to HTTP is refused. Requests to loopback, link-local and private addresses are refused, checked after name resolution, unless `allowLocal: true` is passed. Certificate verification cannot be turned off. Bodies are capped by `maximumBytes` (default 64_000_000). A connection failure, timeout or TLS error throws `NetworkError`; an HTTP error status does not, unless `throwOnFailure` is true.

| Function | Description |
| --- | --- |
| `Http.Get(url, headers = null, query = null, timeout = 30Seconds, throwOnFailure = false)` | Returns an `HttpResponse`. |
| `Http.Post(url, body = null, jsonBody = null, formFields = null, headers = null, query = null, timeout = 30Seconds, throwOnFailure = false)` | `jsonBody` is serialized with Json and sets the content type. `formFields` sends a url-encoded form. `body` is a string or `Bytes`. |
| `Http.Send(method, url, ...)` | Same parameters as `Post`, with an `HttpMethod`. |
| `Http.GetJson(url, headers = null, query = null, timeout = 30Seconds)` | Gets and parses a Json body. Throws `NetworkError` for any non-success status. |
| `Http.Download(url, path, headers = null, timeout = null, overwrite = false, maximumBytes = 1_000_000_000)` | Streams the body to a temporary file and renames it into place, so a failed download leaves nothing. Needs `WriteFiles`. It refuses to replace an existing file unless `overwrite`, never sets the executable bit, and follows the protected-location rules. |

`HttpResponse` fields: `Success` (status 200 to 299), `Status`, `Headers` (a map with lowercase names), `Text`, `Bytes`.

## Storage

Small persistent key-value storage for the application, saved as Json. `persisted` states use the same store. Each named runtime has its own storage, so work on a headless `agent` runtime never touches the user's data. Storage belongs to a file: it is keyed by the `application` `Name` and the file's location, and a different file claiming the same name is an error unless both declare `SharedStorage: true`. Storage directories are `0700` and files `0600`. Storage is the application's private area of the machine data store, described next.

| Function | Description |
| --- | --- |
| `Storage.Get(key, default = null)` | Stored value or the default. |
| `Storage.Set(key, value)` | Stores a Json-serializable value. |
| `Storage.Remove(key)` | Removes a key. |
| `Storage.Keys()` | List of keys. |
| `Storage.DataDirectory()`, `Storage.CacheDirectory()`, `Storage.ConfigurationDirectory()` | The application's own folder under the user's data, cache or configuration location, named after the application and created on first use. Using the files in it still needs `ReadFiles` and `WriteFiles`. |

## DataStore

A machine-wide store that every script can use to keep data and share it with other scripts. It is the common place for settings and data that more than one script needs (a theme, a contact list, a counter), where `Storage` is private to one application. Keys are paths of segments joined by `/` (`settings/theme`, `contacts/7f3a`), each segment made of letters, digits, `.`, `_` or `-`, at most 256 characters in all, and never `..`. Values are Json-serializable (numbers, strings, booleans, `null`, colors, durations, enumeration members, records, lists and maps of them), at most 1 MiB each. Reads and writes need `ReadStore` and `WriteStore`, optionally limited to key prefixes with `application` `StorePaths`.

The store lives in one SQLite file per runtime, shared by every instance of that runtime and every file, and it survives restarts. A change made by one script is delivered to every other script watching that key within a frame. `Storage` is the application's private area of the same store, under `app/<name>/`, which other scripts cannot reach unless their `StorePaths` name it.

| Function | Description |
| --- | --- |
| `DataStore.Get(key, default = null)` | *Suspends.* The stored value, or the default. |
| `DataStore.Set(key, value)` | *Suspends.* Stores a value. Last writer wins. |
| `DataStore.Remove(key)` | *Suspends.* Deletes a key and returns whether it existed. |
| `DataStore.Exists(key)` | *Suspends.* Whether the key has a value. |
| `DataStore.Keys(prefix = "")` | *Suspends.* The keys that start with the prefix, sorted. |
| `DataStore.Update(key, transform, default = null)` | *Suspends.* An atomic read-modify-write: calls `transform(current)` with the stored value (or the default) and stores the result, retrying if another script wrote the key in the meantime. Returns the new value. The way to increment a shared counter safely. |
| `DataStore.Transaction(action)` | *Suspends.* Runs the action with all of its store reads and writes applied together or not at all. |
| `DataStore.Watch(prefix = "")` | A `Stream` of `StoreChange` records (`Key`, `Kind` a `StoreChangeKind`, `Value`, `Writer` the name of the instance that wrote it), one per change under the prefix, including changes by other scripts. |
| `DataStore.Collection(name)` | A `StoreCollection` for a set of records kept under `name/`. |

`StoreCollection` handle (all *suspend* except `Watch`): `Add(value)` stores a value under a new generated key and returns the key, `Get(key)`, `Set(key, value)`, `Remove(key)`, `All()` (a list of `[key, value]` pairs in the order added), `Find(predicate)` (the first pair whose value matches, or `null`), `Count()`, and `Watch()`.

Use a `shared` state (`state theme = .Dark shared "ui/theme"`) when one value should simply follow the store. Do not keep secrets in the store, because every script with `ReadStore` can read it.

## FileSystem and Path

All `FileSystem` functions *suspend*. Errors are `InputOutputError` with the path in the message and in `Data` (`Path`, `Operation`). Writes and appends do not follow a symbolic link in the final path component. Created files are readable only by the user. Reads need `ReadFiles`; writes, removals and moves need `WriteFiles`. Relative paths resolve against the instance's working directory, which is the directory of the entry file.

| Function | Description |
| --- | --- |
| `FileSystem.ReadText(path)`, `FileSystem.ReadLines(path)`, `FileSystem.ReadBytes(path)` | Contents, decoded as UTF-8 for the text forms. |
| `FileSystem.WriteText(path, text)`, `FileSystem.AppendText(path, text)`, `FileSystem.WriteBytes(path, data)` | Create parent directories as needed. `Write` is atomic. |
| `FileSystem.Exists(path)`, `FileSystem.IsFile(path)`, `FileSystem.IsDirectory(path)` | Tests. |
| `FileSystem.ListDirectory(path, recursive = false)` | List of `DirectoryEntry` records (`Name`, `Path`, `IsFile`, `IsDirectory`, `IsSymbolicLink`, `Size`, `Modified`), sorted by path. `Path` is absolute, `Size` is bytes and `Modified` is Unix milliseconds. Hidden files are included and symbolic links are listed but not followed. An unreadable directory throws `InputOutputError`. |
| `FileSystem.Glob(pattern, baseDirectory = null, includeDirectories = false)` | Absolute paths of files (and directories with `includeDirectories`) whose path relative to the base matches the pattern. `*` and `?` stay within one folder, and `**` matches any number of folders, including none, so `**/*.log` matches `a.log`. |
| `FileSystem.GetInformation(path)` | One `DirectoryEntry`, or `null`. |
| `FileSystem.CreateDirectory(path)` | Creates the directory and parents. Does nothing if it exists. |
| `FileSystem.Remove(path, recursive = false)` | Throws `InputOutputError` on a non-empty directory unless `recursive`. |
| `FileSystem.MoveToTrash(path)` | Moves to the desktop trash, so the user can recover it. |
| `FileSystem.Copy(source, destination, overwrite = false, exclude = [])` | Copies a file, or a whole folder recursively, creating missing parent folders and keeping modification times and permissions. `exclude` takes patterns as in `Path.Matches`. Throws `InputOutputError` if the destination exists and `overwrite` is false. |
| `FileSystem.Move(source, destination)` | Throws `InputOutputError` if the destination exists. |
| `FileSystem.CreateTemporaryDirectory()` | A new empty temporary directory, removed when the instance ends. |
| `FileSystem.Watch(path, recursive = false)` | A `Stream` of `FileChange` records (`Kind` a `FileChangeKind`, `Path`). Events are coalesced over 50 milliseconds. |

| `Path` function | Description |
| --- | --- |
| `Path.Combine(...parts)` | Joins with `/`. An absolute part replaces everything before it. |
| `Path.Directory(path)`, `Path.FileName(path)`, `Path.Stem(path)`, `Path.Extension(path)` | Components. `Extension` includes the dot. |
| `Path.Absolute(path)`, `Path.Relative(path, base)` | Absolute and relative forms. `Absolute` also normalizes (`..`, repeated and trailing separators). `Relative` has no `./` prefix. |
| `Path.Matches(pattern, path)` | Whether a path matches a pattern without touching the file system. A pattern with no `/` matches the file name at any depth (`*.log`), and otherwise is matched against the whole path (`build/**`). |
| `Path.Expand(path)` | Expands a leading `~`. |
| `Path.Within(base, path)` | The absolute path, or throws `ValueError` if it is outside `base` once `..` and symbolic links are resolved. Use it on any path built from outside data, because `Path.Combine` lets an absolute part replace the base. |

## System and Environment

Facts and control of the machine. Functions that read the system *suspend*.

| Member | Description |
| --- | --- |
| `System.Platform`, `System.Architecture` | A `Platform` member and an `Architecture` member. |
| `System.HomeDirectory`, `System.UserName`, `System.HostName`, `System.ProcessorCount` | Constants. |
| `System.WorkingDirectory()` | The instance's working directory. |
| `System.Information()` | A `SystemInformation` record: `OperatingSystem` (name and version text), `Kernel`, `Uptime` (duration), `Locale`, `TimeZone`. |
| `System.Memory()` | A `MemoryInformation` record, sizes in bytes: `Total`, `Available`, `Used`, `SwapTotal`, `SwapUsed`. |
| `System.ProcessorUsage()` | Fraction from 0 to 1 used since the previous call (the first call samples for 100 milliseconds). |
| `System.Disks()` | List of `DiskInformation` records, sizes in bytes: `Mount`, `Device`, `FileSystemType`, `Total`, `Used`, `Available`. Pseudo file systems are omitted. |
| `System.Processes()` | Needs `ReadProcesses`. List of `ProcessInformation` records: `ProcessId`, `ParentProcessId`, `Name`, `CommandLine`, `User`, `MemoryBytes`, `StartedAt` (Unix milliseconds). |
| `System.SendSignal(processId, signalToSend = Signal.Terminate)` | Sends a signal to any process the user may signal. `Signal.Stop` pauses a process and `Signal.Continue` resumes it. Needs `Shell`. |
| `System.Battery()` | A `BatteryInformation` record (`Level` from 0 to 1, `IsCharging`, `TimeRemaining`, a duration or `null`), or `null` when the machine has no battery. |
| `System.NetworkInterfaces()` | List of `NetworkInterfaceInformation` records: `Name`, `Addresses`, `IsUp`, `ReceivedBytes`, `SentBytes`. |
| `System.BatteryChanges()` | A `Stream` of `BatteryInformation` records, one whenever the level, charging state or remaining time changes. |
| `System.Lock()`, `System.Suspend()`, `System.PowerOff()`, `System.Reboot()` | Power and session control through the login manager. Need `Power`. |
| `System.Open(target)` | Opens a file or URL with the default application (`xdg-open`). Needs `Shell`. |
| `Environment.Get(name, default = null)` | Environment variable. Needs `Environment`. |
| `Environment.Set(name, value)` | Sets a variable for processes this instance starts later. It never changes the runtime's own environment. Needs `Environment`. |
| `Environment.GetAll()` | Map of the instance's environment. Needs `Environment`. The runtime itself starts with a reduced environment (`HOME`, `PATH`, `LANG`, `XDG_*`, `AUTOSYS_*`, `DISPLAY`, `WAYLAND_DISPLAY`, `DBUS_SESSION_BUS_ADDRESS`) and not the first client's, and names containing `TOKEN`, `SECRET`, `KEY` or `PASSWORD` are left out of `GetAll` and returned only by an explicit `Get`. |

## Process

A command argument is a string (run with `/bin/sh -c`), a command literal (run with `/bin/sh -c`, with interpolated values quoted), or a list of strings (run directly as program and arguments, no shell). Prefer a command literal or a list: they cannot be broken by spaces or quotes in values.

Options, all named arguments: `workingDirectory`, `environment` (a map merged over the instance environment), `input` (text written to standard input), `timeout` (a duration; the process is killed and `TimeoutError` thrown), `throwOnFailure` (throw `ProcessError` on a non-zero exit), `mergeErrorOutput` (error output is mixed into the output), `detached` (not killed when the instance stops).

| Function | Description |
| --- | --- |
| `Process.Run(command, ...options)` | *Suspends* until exit. Needs `Shell`. Returns a `ProcessResult` record: `Success` (exit code 0), `ExitCode`, `Output`, `ErrorOutput`, `Signal` (a `Signal` member when a signal killed the process, else `null`), `Duration`. |
| `Process.Output(command, ...options)` | *Suspends.* Needs `Shell`. Runs the command and returns its trimmed standard output. Throws `ProcessError`, whose `Data` is the `ProcessResult`, on a non-zero exit. The common case in one call. |
| `Process.Start(command, ...options)` | Does not suspend. Starts a process and returns a `Process` handle without waiting. Needs `Shell`. |
| `Process.FindExecutable(name)` | Absolute path of an executable on `PATH`, or `null`. |

`Process` handle: `ProcessId`, `IsRunning`, `ExitCode`, `Lines` (stream of output lines), `ErrorLines` (stream of error output lines, empty with `mergeErrorOutput`), `Write(text)`, `CloseInput()`, `Wait()` (*suspends*, returns the `ProcessResult` with empty `Output` and `ErrorOutput`, because started processes stream instead of collecting), `Kill(signalToSend = Signal.Terminate)`.

A `Stream` supports `for` iteration, `Next()` (*suspends*, returns the next item or `null` at the end), and `Close()`.

Processes started by an instance are terminated when it stops unless `detached` was set. Output is capped by `maximumOutput` (default 16 MiB). A command given as a string that contains an interpolation is error `E0410`, because text inserted into a shell string can become commands; use a command literal, which quotes values, or a list. A value that may start with `-` is passed after `--` where the program supports it.

## Terminal

A program on a pseudo-terminal, with the emulator that keeps its screen. The `TerminalView` component of `System/Lib/TerminalView.ctrl` draws a session in a window.

| Function | Description |
| --- | --- |
| `Terminal.Open(command, columns = 80, rows = 24, workingDirectory = null, environment = null)` | Needs `Shell`. Starts the program, a list of the program and its arguments (resolved on `PATH` like `Process`), on a new pseudo-terminal with `TERM=xterm-256color` and `COLORTERM=truecolor`, over the instance environment merged with the `environment` map. `columns` and `rows` are 1 to 1000. Returns a `TerminalSession`, which is ended and released when the instance stops. A program that cannot start throws `ProcessError`. |

`TerminalSession` handle:

| Member | Description |
| --- | --- |
| `IsRunning`, `ExitCode`, `Title`, `Columns`, `Rows` | State. `ExitCode` is `null` while the program runs and after `Close()`. `IsRunning` stays true until the program has exited and its last output is on the screen. `Title` is what the program set with an escape sequence. |
| `Write(text)` | Sends text to the program unchanged. |
| `SendKey(key, modifiers = [], text = null)` | Sends a key press as an xterm would: `key` is a `Key` member (or `null` to send only `text`), `modifiers` a list of `ModifierKey`, and `text` the characters the press typed, which win over the key's own character. Cursor keys follow the program's application cursor mode, and Alt prefixes ESC. Scrolls back to the bottom. |
| `Paste(text)` | Sends text inside bracketed paste markers when the program enabled them. Scrolls back to the bottom. |
| `Resize(columns, rows)` | Resizes the screen and tells the program. |
| `ScrollBack(lines)` | Moves the view back through the history by that many lines, forward when negative, clamped to what exists. At least 5000 lines are kept, and the alternate screen of full-screen programs has none. New output keeps the view on the same lines while it is scrolled back. |
| `Snapshot()` | The visible rows as a `TerminalSnapshot`. |
| `Wait(timeout = null)` | *Suspends* until the screen changed since the previous `Wait`. Returns `true` on a change, `false` on timeout, or when the program exited or the session was closed without further change. The first call returns `true` at once, so a loop of `Wait()` draws once and then follows changes. |
| `Close()` | *Suspends.* Kills the program and its child processes and releases the session. |

Records: `TerminalSnapshot` (`Columns`, `Rows`, `CursorColumn`, `CursorRow`, `CursorVisible`, `Title`, `ScrollOffset` lines back from the bottom, `ScrollbackLines` available, `Lines`, `Version` which grows with every change, `Foreground` and `Background` default colors), `TerminalLine` (`Runs`) and `TerminalRun` (`Column`, `Width` in cells, `Text`, `Foreground`, `Background`, `Bold`, `Italic`, `Underline`, `Strike`, `Faint`). A line lists only runs that show something: blank cells with the default background are left out, and inverse video and reverse screen are already applied to the colors. A wide character is a run of its own with `Width` 2.

## Console

For scripts used as command-line tools. Standard input and error belong to the terminal that started the script with `ctrl <file>`, with or without `--daemon`. `Print` output reaches the terminal's standard output the same way. When no terminal is attached, `Console.ReadLine` returns `null` and `Console.ReadAll` returns an empty string.

| Function | Description |
| --- | --- |
| `Console.ReadLine()` | *Suspends.* The next line of standard input without its line ending, or `null` at the end. |
| `Console.ReadAll()` | *Suspends.* The rest of standard input as text. |
| `Console.WriteError(text)` | Writes a line to standard error. |

## Runtime

Access to the runtime and to other scripts.

| Member | Description |
| --- | --- |
| `Runtime.CurrentInstance` | The current `Instance`. |
| `Runtime.ParentInstance` | The instance that started this one, or `null`. |
| `Runtime.File`, `Runtime.Directory` | Absolute, normalized path of the module being executed and of its directory. |
| `Runtime.Version` | Runtime version string. |
| `Runtime.ProcessId` | The id of the runtime process, which owns every window and child process of every script. |
| `Runtime.IsTest` | True while a `test` entity runs, so startup code can choose a different database or skip desktop registration. |
| `Runtime.SetResult(value)` | Sets the instance's result without ending it or choosing an exit code, so a script can return data to `Runtime.Execute` and exit with a code of its own. A JSON-compatible value. |
| `Runtime.Start(file, arguments = [], name = null, detached = false, maximumRestarts = 0, restartDelay = 5Seconds)` | Starts a script and returns its `Instance` without waiting. Needs `RunScripts`. A child stops with its parent unless detached. With `maximumRestarts`, an instance that ends as `Failed` is started again after `restartDelay`, up to that many times (at most 10, with `restartDelay` at least 1 second), and `Instance.RestartCount` counts them. The child's permissions are the intersection of the parent's and its own. Subject to trust approval. |
| `Runtime.Execute(file, arguments = [])` | *Suspends.* Runs a script to completion and returns its result. Throws `ProcessError` if the child failed, whether through an uncaught error or a non-zero exit code. The error's `Data` is a record with the child's `ExitCode`, `Result` and `Error` fields. Needs `RunScripts`. |
| `Runtime.Instances()` | List of running instances. |
| `Runtime.FindInstance(identifierOrName)` | One instance or `null`. |

`Instance` handle: `Identifier`, `Name`, `File`, `Status` (an `InstanceStatus`; reactive, so a binding that reads it updates when it changes), `Result`, `ExitCode`, `Error` (an `Error` value, or `null`), `RestartCount`, `Send(value)`, `Call(functionName, ...arguments)` (`functionName` is the public function's name as text, because the callee is another script), `Logs(count = 100)` (the newest log entries as `LogEntry` records: `Time`, `Instance`, `Level` a `LogLevel`, `Message`, `Kind`, `File`, `Line`, `Column`, `StackTrace`, `Data`), `FollowLogs()` (a `Stream` of new `LogEntry` records), `Stop()`, `Restart()`, `Reload()`, `Wait()` (*suspends*, returns the result).

The functions `Runtime.Instances` and `Runtime.FindInstance`, and every member of an `Instance` other than `Status`, need `RunScripts`. `Call`, `Send`, `Logs`, `FollowLogs`, `Restart` and `Stop` only work on instances the caller started or whose `application` declares `Callable: true`.

`Status` is `Starting` until the instance has started, `Running` while it runs, `Stopped` when it ended normally with exit code 0, and `Failed` when it ended with an uncaught error or a non-zero exit code. `Error` and `ExitCode` explain a failure.

Values crossing an instance boundary (`Send`, `Call` arguments and results, `Result`) must be JSON compatible and are copied. A function, handle, or cyclic value throws `TypeError`.

## UserInterface

Controls this script's own interface.

| Function | Description |
| --- | --- |
| `UserInterface.SetTheme(theme)` | Activates a theme for the instance. |
| `UserInterface.Dialog.Open(title = null, allowMultiple = false, filters = [], startDirectory = null)` | *Suspends.* Native file chooser. `filters` is a list of `FileFilter(name, patterns)` records. Returns a list of paths, or `null` if cancelled. |
| `UserInterface.Dialog.Save(title = null, fileName = null, filters = [], startDirectory = null)` | Returns one path or `null`. |
| `UserInterface.Dialog.Folder(title = null, startDirectory = null)` | Returns a folder path or `null`. |
| `UserInterface.Dialog.Message(text, title = null, buttons = [DialogButton.Okay])` | Returns the pressed `DialogButton`. |
| `UserInterface.Dialog.Confirm(text, title = null)` | Returns true for the affirmative answer. |
| `UserInterface.Dialog.Error(text, title = null)` | Shows an error message with an acknowledgement button. |
| `UserInterface.Dialog.Prompt(text, title = null, default = "")` | Asks for a line of text. Returns it, or `null` if cancelled. |

## Desktop

The user's desktop session, outside this script's own windows. Whatever the session cannot do throws `UnsupportedError` naming the missing capability, and `Desktop.Supports` tells in advance. Functions that act on other applications, read the screen or inject input need `ReadWindows`, `ControlWindows`, `ControlInput`, `CaptureScreen` or `GlobalHotkeys` as the Permissions section lists, and all of them *suspend* except `Supports`, `Capabilities`, `SessionKind` and `Environment`, which are synchronous and safe in bindings. Notifications, the clipboard (`Clipboard`), displays and the application list need no other permission.

| Function | Description |
| --- | --- |
| `Desktop.Notify(title, body = "", urgency = NotificationUrgency.Normal, icon = null)` | Shows a desktop notification. |
| `Desktop.Clipboard.Read()`, `Desktop.Clipboard.Write(text)`, `Desktop.Clipboard.Clear()` | Text clipboard. `Read` needs `ClipboardRead`, and `Write` and `Clear` need `ClipboardWrite`. |
| `Desktop.Displays()` | List of `DisplayInformation` records: `Name`, `X`, `Y` (origin in desktop space), `Width`, `Height`, `Scale`, `IsPrimary`. All desktop coordinates, here and in `DesktopWindow` and the pointer functions, are logical pixels in one desktop space, where a secondary display can have a non-zero origin or negative coordinates. |
| `Desktop.Applications()` | List of installed applications as `ApplicationInformation` records: `Identifier`, `Name`, `Description`, `Icon`. The command line is deliberately not exposed. |
| `Desktop.Launch(application)` | Starts an application by the `Identifier` of an entry from `Desktop.Applications()`, given as that string or that record. The desktop entry's own command runs, scripts cannot supply a command line, and a record built by hand is rejected. |
| `Desktop.Windows(includeOwn = false)` | List of `DesktopWindow` records: `Identifier` (a string), `Title`, `ApplicationName`, `ProcessId`, `CommandLine` (of the owning process, default `null`), `X`, `Y`, `Width`, `Height`, `IsFocused`, `IsMinimized`, `IsMaximized`, `IsOwn` (a window of this runtime, default false). Windows of this runtime are left out unless `includeOwn` is true. On X11 `ProcessId` is 0 for a window without `_NET_WM_PID`, and then `IsOwn` is false and `CommandLine` is `null`. Capability `ListWindows`. |
| `Desktop.FindApplication(window)` | The `ApplicationInformation` whose desktop entry matches the window's application, or `null`. Used to relaunch what a window belongs to. |
| `Desktop.FindWindow(title = null, applicationName = null)` | First window whose title contains the text and whose application matches, or `null`. |
| `Desktop.FocusWindow(window)`, `CloseWindow`, `MinimizeWindow`, `MaximizeWindow`, `RestoreWindow` | Act on a `DesktopWindow` or its identifier. Capability `ControlWindows`. |
| `Desktop.MoveWindow(window, x, y, width = null, height = null)` | Moves and optionally resizes. Capability `ControlWindows`. |
| `Desktop.SendKey(key, modifiers = [])` | Synthesizes a key press and release in the focused application. Capability `SendInput`. |
| `Desktop.TypeText(text)` | Types text, one character at a time, in the focused application. Capability `SendInput`. |
| `Desktop.MovePointer(x, y)`, `Desktop.ClickPointer(button = MouseButton.Left, count = 1)`, `Desktop.ScrollPointer(deltaX = 0, deltaY = 0)` | Pointer control. Capability `SendInput`. |
| `Desktop.PointerPosition()` | A `Point` record (`X`, `Y`). Needs the `SendInput` capability, because the same input tool reports it. |
| `Desktop.Screenshot(window = null, x = null, y = null, width = null, height = null, path = null)` | Saves a PNG of a window, a region, or the whole desktop and returns the path. Without `path` it is a new temporary file. Capability `CaptureScreen`. |
| `Desktop.RegisterHotkey(key, modifiers, action)` | Calls the function when the combination is pressed anywhere. `modifiers` needs at least one modifier unless the key is a function key, and an instance can hold at most 16 hotkeys. Returns a `Hotkey` handle with `Unregister()`. Capability `GlobalHotkeys`. |
| `Desktop.Capabilities()`, `Desktop.Supports(capability)` | The `DesktopCapability` members available now, and a test for one. |
| `Desktop.GetDoNotDisturb()`, `Desktop.SetDoNotDisturb(enabled)` | Reads and sets the desktop's do-not-disturb mode, through whatever the running desktop and notification service provide. Capability `DoNotDisturb`. |
| `Desktop.SessionKind`, `Desktop.Environment` | A `SessionKind` member and a `DesktopEnvironment` member. |

What each session offers, by capability:

| Capability | AutoSystem | X11 | Wayland |
| --- | --- | --- | --- |
| `ListWindows`, `ControlWindows` | Yes, through the compositor (no per-window minimize) | Yes, when an EWMH window manager runs | No: Wayland gives other applications' windows to the compositor only. |
| `SendInput` | Yes | Yes | No |
| `CaptureScreen` | Yes | Yes | Through the screenshot portal; the user may be asked to approve. |
| `GlobalHotkeys` | Yes | Yes | No |
| `Accessibility` | Yes, when the accessibility bus is on | Yes, when the accessibility bus is on | Same |
| `TrayIcon`, `Notifications`, `Clipboard` | Notifications and clipboard yes, no tray | Yes | Yes |
| `DoNotDisturb` | No | GNOME, KDE and notification daemons that support pausing | Same |

## Compositor

The control socket of the Auto System compositor, only in an Auto System session (`Desktop.SessionKind` is `SessionKind.AutoSystem`). Every function needs `Compositor`. The typed wrappers (windows, outputs, modes, wallpapers, notifications) are scripts that call these.

| Function | Description |
| --- | --- |
| `Compositor.Call(command, arguments = null)` | *Suspends.* Sends one command of the compositor's line protocol with its other fields as a `Map` and returns the reply as a `Map` without its `id`. A refused command throws `ProcessError` with the compositor's reason. |
| `Compositor.Events()` | A `Stream` of the pushed events as `Map`s, each with an `event` name: `window_opened`, `window_changed`, `window_closed`, `focus_changed`, `mode_changed`, `outputs_changed`, `lock_changed` and `thumbnail`. |
| `Compositor.Thumbnail(window)` | *Suspends.* The path of a PNG with the current thumbnail of a window. The file name carries the thumbnail's sequence number, so a changed thumbnail has a new path. |
| `Compositor.SocketPath()` | The path of the control socket. |

## Agents

The agent machinery of the Auto System, only in an Auto System session. Every function of `Sessions`, `Agents`, `Providers`, `Questions`, `Setup`, `FirstRun`, `Boot` and `Tour` needs `Agents`; `Markdown` needs nothing. Functions return `Map`s with camelCase keys and the pages in `System/` turn them into records. Sessions and setup flows are addressed by identifier. A failure of the agent tool or of a session throws `ProcessError`, an unknown identifier `NotFoundError`. Every `Stream` ends when its instance stops.

### Sessions

Sessions stay open in the runtime until closed, so a script can look at another one while an agent keeps working in the first.

| Function | Description |
| --- | --- |
| `Sessions.List()` | *Suspends.* The stored sessions, newest first: `id`, `name` (null when the user gave none), `created` (Iso8601 text or null), `isStarted`, `completed`, `completedAt`, `working`. |
| `Sessions.Create(agent = null)` | *Suspends.* Starts a session with the agent of that identifier or the default agent, keeps it open and returns its identifier. |
| `Sessions.Open(session)` | *Suspends.* Opens a stored session unless open and returns the `Map` of its agent or null. |
| `Sessions.History(session, limit = 80)` | *Suspends.* The newest events of an open session, oldest first, as event maps of the kinds `input`, `message`, `toolCall`, `toolResult` and `failure`. |
| `Sessions.Prepare()` | *Suspends.* Starts a session for the default agent ahead of the next request, and again whenever an agent finishes, so a request does not wait for the agent's process. `Create` hands it out; it is not listed until then. |
| `Sessions.Send(session, text, note = null)` | *Suspends.* Sends a message, opening the session first and moving it out of the completed ones. The agent is told the note with the message, outside the conversation shown. |
| `Sessions.Interrupt(session)` | *Suspends.* Interrupts the agent. |
| `Sessions.Close(session)` | *Suspends.* Stops keeping the session open; it stays stored. |
| `Sessions.Delete(session)` | *Suspends.* Deletes the session with its name and completion mark. |
| `Sessions.Rename(session, name)` | *Suspends.* Names a session; a blank name removes the name. |
| `Sessions.Complete(session)`, `Sessions.Reopen(session)` | *Suspends.* Marks a session completed or not completed. |
| `Sessions.Expired(age)` | *Suspends.* The identifiers of the sessions completed longer ago than the `Duration`. |
| `Sessions.Agent(session)` | *Suspends.* The `Map` of the agent a session runs with (the default agent when unknown) or null. |
| `Sessions.SwitchAgent(session, agent)` | *Suspends.* Runs an open session with another agent of the same provider; another provider throws `ProcessError`. |
| `Sessions.IsWorking(session)` | Whether the agent of an open session is working. |
| `Sessions.Events(session = null)` | A `Stream` of the live events of one or every open session: `session`, `kind` (`delta`, `message`, `input`, `toolCall`, `toolResult`, `failure`, `state`, `interrupted`, or `escalated` when a large request goes on at high effort) and the fields the kind uses (`text`, `id`, `name`, `input`, `output`, `isError`, `working`). |
| `Sessions.Changes()` | A `Stream` of `Map`s with `session`, one whenever a session was completed or reopened. |

### Agents, providers and questions

| Function | Description |
| --- | --- |
| `Agents.List()` | *Suspends.* The agents in the order they were added: `id`, `name`, `providerId`, `modelId` (null for the provider's default), `settings` (a `Map`), `isDefault`. |
| `Agents.Get(id)`, `Agents.Default()` | *Suspends.* One agent `Map` or null. |
| `Agents.Save(agent)` | *Suspends.* Adds or replaces an agent given as a `Map` with `name`, `providerId` and optionally `id`, `modelId`, `settings`; the first agent becomes the default. Returns the identifier. |
| `Agents.Delete(id)` | *Suspends.* Whether it was deleted; the last agent cannot be. |
| `Agents.SetDefault(id)` | *Suspends.* Makes an agent the default; an unknown one throws `ValueError`. |
| `Agents.Changes()` | A `Stream` of `Map`s, one whenever the agents or the default changed. |
| `Providers.List()` | The providers: `id`, `displayName`, `vendor`, `termsUrl`, `badge`, `detail`, `apiKeyHint`, `signInCommand`, `requiresSignIn`, `defaultModel`. |
| `Providers.Status(provider)` | *Suspends.* `installed`, `signedIn`, `loggedIn`, `method`, `plan`, `hasApiKey`. |
| `Providers.Models(provider)` | *Suspends.* The models: `id`, `name`, `description`, `acceptsImages`, `callsTools`, `contextLimit`, `maxContextLimit`, `isDefault` and `settings` (`id`, `name`, `description`, `kind` as `Choice`, `Toggle` or `Number`, `choices`, `minimum`, `maximum`, `default`). Empty when the tool is not installed. |
| `Providers.DefaultSettings(provider, model)` | *Suspends.* The starting values of a model's settings as a `Map`. |
| `Providers.SaveApiKey(provider, apiKey)` | *Suspends.* Tries the key and keeps it when it works. Returns null, or what is wrong with it. |
| `Questions.Pending()` | The questions the agent waits on, oldest first: `id`, `text`, `asked`. |
| `Questions.Answer(question, answer)` | Whether there was such a question. |
| `Questions.Changes()` | A `Stream` of `Map`s, the first at once: `pending` and `asked` (the newest question when one was added, else null). |

### Setup, first run, boot and tour

An agent creation flow (choose provider, install, sign in with a subscription or an API key, choose model) is addressed by the identifier `Setup.Create()` returns. `FirstRun.AgentFlow()` is the identifier of the flow inside the first run.

| Function | Description |
| --- | --- |
| `Setup.Create()` | Starts a flow and returns its identifier. |
| `Setup.Close(setup)` | *Suspends.* Abandons and forgets the flow, stopping what it ran. |
| `Setup.State(setup)` | Everything the pages show: `step` (`ChooseProvider`, `Install`, `SignIn`, `ChooseModel`, `Done`), `error`, `busy`, `providerId`, `providerName`, `apiKeyHint`, `log`, `preparation` (`name`, `state` as `Pending`, `Working`, `Done` or `Failed`, `detail`), `signInStatus`, `percent`, `currentTask`, `editing`, `created`, `login` (null or `url`, `output`, `status`, `isAutomatic`). |
| `Setup.Events(setup)` | A `Stream` of state maps, the first at once. |
| `Setup.Reset(setup)`, `Setup.Edit(setup, agent)`, `Setup.ChooseProvider(setup, provider)`, `Setup.RetryInstall(setup)`, `Setup.ChangeProvider(setup)`, `Setup.BeginLogin(setup)`, `Setup.OpenBrowser(setup)`, `Setup.ClearError(setup)` | *Suspends.* Moves the flow along; `Edit` takes the identifier of the agent to change. |
| `Setup.UseApiKey(setup, apiKey)`, `Setup.SubmitCode(setup, code)` | *Suspends.* Signs in with a key or with the code the sign-in page returned. |
| `Setup.Finish(setup, name, model = null, settings = null)` | *Suspends.* Creates (or saves the edited) agent, downloading its model first when needed. |
| `FirstRun.AgentFlow()` | The flow identifier of the first run's Agent step. |
| `FirstRun.State()` | `step` (`Network`, `Password`, `Agent`, `Setup`, `Done`), `error`, `busy`, `log`, `progress` (null or `index`, `total`, `stepId`, `title`, `phase`, `summary`, `activity`, `output`), `percent`, `currentTask`. |
| `FirstRun.Events()` | A `Stream` of state maps, the first at once. |
| `FirstRun.Start()`, `ConfirmNetwork()`, `SetPassword(password)`, `RunSetup()` | *Suspends.* Advance the first run; `RunSetup` returns when the setup ended. |
| `FirstRun.SkipPassword()`, `FirstRun.ClearError()` | Moves on without a password; forgets the error. |
| `Boot.Notice()`, `Boot.Dismiss()` | The text to tell the user about an unusual start, or null; forgets it. |
| `Boot.Log(everything = false, previousBoot = false)` | *Suspends.* The newest system log lines as text. |
| `Tour.Seen()`, `Tour.MarkSeen()` | Whether the introduction was shown and closed; records it. |

### Markdown

| Function | Description |
| --- | --- |
| `Markdown.Parse(text)` | A list of block `Map`s with `kind`: `heading` (`level`, `inlines`), `paragraph` (`inlines`), `code` (`language`, `text`), `quote` (`blocks`), `list` (`ordered`, `start`, `items`, each a list of blocks), `table` (`header`, `alignments`, `rows`, cells being inline lists) and `rule`. Inlines are maps with `kind`: `text`, `code` (`text`), `strong`, `emphasis`, `strike` (`children`), `link` (`url`, `children`), `image` (`text` as alt, `url`) and `break`. Pure: it does no I/O and needs no permission. |

## Accessibility

Reads and operates other applications through the desktop accessibility interface (AT-SPI). It works on X11 and Wayland, needs no pixel matching, and addresses controls by role and name. Reading needs `ReadWindows` and acting needs `ControlInput`, and the `Accessibility` capability must be present; all functions *suspend*. Password fields report no text and refuse `SetText`, and the runtime's own windows and approval dialogs are not visible through it. Applications must expose accessibility data, which GTK, Qt and most browsers do (some Electron apps need a launch flag).

| Function | Description |
| --- | --- |
| `Accessibility.Applications()` | List of application names that expose an interface. |
| `Accessibility.Find(application = null, role = null, name = null)` | First element matching all given criteria (`role` an `AccessibleRole`, `name` a substring), or `null`. |
| `Accessibility.FindAll(application = null, role = null, name = null)` | All matches. |

`AccessibleElement` handle: `Name`, `Role`, `Text`, `Value`, `IsEnabled`, `IsFocused`, `X`, `Y`, `Width`, `Height`, `Parent`, `Children()`, `Find(role = null, name = null)`, `FindAll(role = null, name = null)`, `Click()` (the default action), `Toggle()`, `Select()`, `Focus()`, `SetText(text)`. A stale element throws `NotFoundError`.

## Dbus

The Linux desktop is largely a set of D-Bus services (media players, network, power, notifications, system services). Needs `Dbus`; all functions *suspend*. `bus` is a `MessageBus` member.

| Function | Description |
| --- | --- |
| `Dbus.Call(bus, service, objectPath, interface, member, arguments = [], signature = null)` | Calls a method and returns its result. |
| `Dbus.GetProperty(bus, service, objectPath, interface, property)` | Reads a property. |
| `Dbus.SetProperty(bus, service, objectPath, interface, property, value)` | Writes a property. |
| `Dbus.Subscribe(bus, service = null, objectPath = null, interface = null, member = null)` | A `Stream` of `DbusSignal` records (`Sender`, `ObjectPath`, `Interface`, `Member`, `Arguments`). Omitted filters match everything, but at least one of `service`, `objectPath` or `interface` is required. |
| `Dbus.ListServices(bus)` | The well-known names of the services on the bus, sorted. Unique connection names such as `:1.42` are left out. |
| `Dbus.Describe(bus, service, objectPath)` | The interfaces of an object as a list of `DbusInterface` records (`Name`, `Methods`, `Properties`, `Signals`), each member a `DbusMember` record with `Name` and `Signature`: the input signature for a method, the type for a property and the argument types for a signal. The way to discover what an object offers without reading XML. |
| `Dbus.Introspect(bus, service, objectPath)` | The same description as the raw XML text. |
| `Dbus.Proxy(bus, service, objectPath, interface)` | A `DbusProxy` that remembers the four coordinates. Its members are `Call(member, arguments = [])`, `GetProperty(property)`, `SetProperty(property, value)` and `Subscribe(member = null)`. Prefer it when more than one call goes to the same interface. |

Arguments are converted to the types the method declares, found by introspection, so `signature` is only needed for methods that cannot be introspected. A map becomes a dictionary (an empty `Map()` is an empty dictionary), a list becomes an array, and a value is wrapped in a variant wherever the signature asks for one, so `a{sv}` and `v` parameters take plain script values. `SetProperty` wraps the value in the property's declared type. Property changes arrive as `org.freedesktop.DBus.Properties` `PropertiesChanged` signals whose `Arguments` are `[interfaceName, changedProperties, invalidatedNames]`. Results become strings, integers, floats, booleans, lists and maps. Variants are unwrapped and object paths are strings. Errors reported by the service throw `ProcessError` with the D-Bus error name in `Message`. A value that does not fit the declared type throws `ValueError`, and only the conversions above happen. The system bus, and session services that run programs or hold secrets (`org.freedesktop.systemd1`, `org.freedesktop.login1`, `org.freedesktop.PackageKit`, Flatpak, `org.freedesktop.secrets`, the desktop shell, and the remote-desktop and global-shortcut portals), need `Shell` in addition to `Dbus`. `Dbus.Subscribe` requires at least one of `service`, `objectPath` or `interface`.

## Automation

Drives this instance's own windows as a user would: by addressing nodes through their `Name` (`MainWindow.SaveButton`), then clicking, typing and pressing keys. It is what `test` entities use, and what `ctrl input` uses from outside. Interaction goes through the same event path as real input, so a passing automated click means a real click works.

| Function | Description |
| --- | --- |
| `Automation.FindText(text, window = null)` | The first node whose displayed text equals the text. Throws `NotFoundError`, listing the texts that do exist, when there is none. |
| `Automation.Click(node)`, `DoubleClick(node)`, `RightClick(node)`, `Hover(node)` | Pointer actions at the node's center. |
| `Automation.TypeText(node, text, replace = true)` | Focuses the node and types the text, replacing what the node held unless `replace` is false. |
| `Automation.Select(node, value)` | Chooses a value in a `Dropdown`, a row in a `ListView` or `TableView` (by item), or a tab in a `TabView`. |
| `Automation.Text(node)` | The text the node currently displays. |
| `Automation.PressKey(key, modifiers = [])` | Sends a key to the focused node. |
| `Automation.Scroll(node, deltaX = 0, deltaY = 0)` | Wheel input. |
| `Automation.Focus(node)` | Moves keyboard focus. |
| `Automation.Screenshot(window = null, path = null)` | Renders a window to a PNG and returns the path. |
| `Automation.Tree(window = null)` | A text outline of the window's nodes: kind, `Name`, position and size, and the properties that matter (text, value, checked, enabled). |
| `Automation.WaitUntil(condition, timeout = 5Seconds)` | *Suspends* until the function returns true. Throws `TimeoutError` otherwise. |
| `Automation.Stub(target, replacement)` | Replaces a built-in or script function for the rest of the test with another function (a stub may declare fewer parameters than the original), such as `Automation.Stub(Desktop.Windows, () => fakeWindows)`, `Automation.Stub(UserInterface.Dialog.Confirm, () => true)` or `Automation.Stub(Database.Open, target => Database.OpenInMemory())`. This is how tests isolate the machine, dialogs and the network. |
| `Automation.CallsTo(target)` | The argument lists of every call made to a stubbed function so far, as a list of lists. Each list holds the argument values in parameter order with defaults filled in, so named and positional calls look the same. |
| `Automation.Windows()` | The `Window` handles currently open, including those opened with `Open`, for use with `Automation.Tree(window)`. |
| `Automation.SetValue(node, value)` | Sets the value of a `Slider`, `DatePicker`, `CheckBox`, `Switch` or `Input` as a user would, firing its `Change` event. |
| `Automation.Restart(stored = null)` | Stops the test's instance and starts the file again. `stored` is a map from persisted state name to a saved value in the form it would have in the storage file (a state's `formerly` name is accepted too, because saved data uses it, and values for `secret` states are ignored), which is how a test starts from data written by an older version. |
| `Automation.AdvanceTime(duration)` | In tests, moves the virtual clock forward, firing due timers in order. |

## Task and Log

| Function | Description |
| --- | --- |
| `Task.Start(action, ...arguments)` | Calls `action` with the arguments as a new concurrent task and returns its `Task` handle at once, without waiting. The new task first runs when the calling task next suspends or finishes, because tasks of one instance never run at the same time. Use a named function with arguments (`Task.Start(LoadForecast, city)`) or a lambda that closes over local values (`Task.Start(() => Process.Run(command))`). Inside a binding it throws `ValueError`. |
| `Task.All(tasks)` | *Suspends* until all finish and returns their results in order. The first failure cancels the rest and is rethrown. |
| `Task.Select(items, action, maximumConcurrency = 4)` | *Suspends.* Calls the function for every item, with at most that many running at once, and returns the results in order. The first failure cancels the rest and is rethrown. The way to run many requests or commands in parallel. |
| `Task.First(tasks)` | *Suspends* until the first task finishes successfully, cancels the rest and returns its result. A task that fails does not end the race, and if every task fails the last error is rethrown. |
| `Task.WithTimeout(limit, action)` | Runs the action as a task. After `limit` it cancels that task and every task it started, and throws `TimeoutError`. Test `failure.Kind` to tell a timeout from another failure. |
| `Log.Debug(message, data = null)`, `Log.Information`, `Log.Warning`, `Log.Error` | Structured log entries, written to the instance log and to attached viewers. |

`Task` handle: `IsCompleted`, `Result`, `Cancel()`, `Wait()` (*suspends*, returns the result or rethrows the task's error, and throws `CancelledError` if the task was cancelled). `Wait()` is how any handle is waited for, as with `Process.Wait()` and `Instance.Wait()`. `Task.All` and `Task.First` take lists of `Task` handles such as those `Task.Start` returns.

## Widgets

### Common properties

Every node accepts the style properties from the language, plus:

| Property | Type | Description |
| --- | --- | --- |
| `Name` | identifier | Names the node for refs, tests and `ctrl input`. Defaults to a name made from the label and widget (`AddButton`). |
| `Visible` | Condition | False removes the node from layout and rendering. Default true. |
| `Enabled` | Condition | False disables interaction and applies the `Disabled` state. Default true. |
| `Selected` | Condition | True applies the `Selected` state. Default false. |
| `Tooltip` | Text | Shown after a short hover delay. |
| `Style` | style or list | Reusable styles. |
| `Focusable` | Condition | Whether the node can take keyboard focus. Defaults per widget. |
| `TabIndex` | Integer | Focus order. Defaults to tree order. |
| `WindowDrag` | Condition | True makes the node a drag region that moves an undecorated window. Default false. |

A node may contain a `ContextMenu` child (see Menus), which opens on right-click.

Common event payload members: pointer events carry `X`, `Y` (relative to the node), `WindowX`, `WindowY`, `Button` (a `MouseButton`), `ClickCount`, `Modifiers`. Key events carry `Key` (a `Key`), `Text`, `Modifiers`, `Repeat`. Wheel events carry `DeltaX`, `DeltaY`. `Modifiers` is a list of `ModifierKey`. Every event has `StopPropagation()`. Events a node does not handle bubble to its parent.

Common events: `Click`, `DoubleClick`, `RightClick`, `Press`, `Release`, `PointerEnter`, `PointerLeave`, `PointerMove`, `Wheel`, `KeyDown`, `KeyUp`, `GotFocus`, `LostFocus`. Window handlers receive `Close(event)`, whose `event.Cancel()` keeps the window open, `Resize(event)` with `event.Width` and `event.Height`, `Open`, and `Drop(paths)` with the dropped file paths. A handler that uses no payload leaves out the parentheses (`on Close`).

A `Name` used inside `for`, `item` or `cell` content labels many instances and gives a `NodeSet`, which is indexed by the item's key or by position and can be iterated. Ref members common to all nodes: `Focus()`, `Visible`, `Width`, `Height` (resolved size), `X`, `Y` (position in the window), plus every property of the widget.

### Default events

A node line can end with `=> Statement` for the widget's default event: `Click` for `Button`, `MenuItem`, `Text` and `Image`, `Submit` for `Input`, `Change` for `TextArea`, `CheckBox`, `Switch`, `Slider`, `Dropdown`, `DatePicker` and `TabView`, `Select` for `ListView` and `TableView`, and `Scroll` for `ScrollView`. The payload is available as `event` inside the statement, a record with a field for each parameter of the event's `on` form (`event.Value`, `event.Checked`, `event.Index`, `event.X`, `event.Y`).

### Key names

Shortcuts and `event.Key` use the `Key` enumeration. Its members are the letters `A` to `Z`, the digits `Digit0` to `Digit9`, `F1` to `F24`, `Left Right Up Down`, `Home End PageUp PageDown Insert Delete Backspace`, `Enter Tab Escape Space`, and punctuation by name (`Comma Period Slash Backslash Minus Equals Semicolon Quote Backquote BracketLeft BracketRight`). A shortcut combines a key with `ModifierKey` members: `shortcut Key.S with ModifierKey.Control => Save()`, or `with [ModifierKey.Control, ModifierKey.Shift]` for several.

### Containers

| Widget | Primary argument | Notes |
| --- | --- | --- |
| `Row` | none | Flex container, horizontal. |
| `Column` | none | Flex container, vertical. |
| `Stack` | none | Overlays children. Non-absolute children are sized by their own rules and positioned by `Align` and `Justify`. |
| `Grid` | none | Property `Columns` (integer, or a list of lengths). `ColumnGap` and `RowGap` apply. A child may set `ColumnSpan` and `RowSpan`. |
| `ScrollView` | none | Properties `Axis` (a `ScrollAxis`, default `ScrollAxis.Vertical`), `ScrollbarVisibility` (a `ScrollbarVisibility`, default `ScrollbarVisibility.Automatic`), `ScrollX`, `ScrollY` (writable). Event `Scroll(event)` with `X`, `Y`. Ref methods `ScrollTo(x, y)`, `ScrollIntoView(node)`. |
| `Splitter` | none | Exactly two children with a draggable divider. Properties `Orientation` (an `Orientation`, default `Orientation.Horizontal`) and `Ratio` (0 to 1, two-way, default 0.5). |
| `TabView` | none | Children are `Tab` nodes. Property `SelectedIndex` (two-way). Event `Change(index)`. A `Tab` has the primary argument `Title`, the property `Enabled`, and the tab's content as its body. |
| `TitleBar` | none | A title bar for undecorated windows: shows the window title (`Title`, defaulting to the window's), is a drag region, and shows the buttons in `Buttons` (a list of `WindowButton` members, default `[.Minimize, .Maximize, .Close]`) that act on the window. Parts `Title` and `Button`. |
| `Spacer` | none | An empty node with `Grow: 1`. |
| `Divider` | none | A thin line sized to the container's cross axis. Property `Orientation` (an `Orientation`, default `Orientation.Horizontal`). |

### Content widgets

| Widget | Primary argument | Properties | Events |
| --- | --- | --- | --- |
| `Text` | `Text` | `Selectable` (Condition), `MaximumLines` (Integer), `Ellipsis` (Condition), `WrapText` (Condition, default true) | |
| `Button` | `Label` | `Variant` (a `ButtonVariant`, default `ButtonVariant.Default`) | `Click` |
| `Input` | `Placeholder` | `Value` (two-way text), `Kind` (an `InputKind`, default `InputKind.Text`), `Secret` (masks the text and keeps the value out of logs, inspection and screenshots, like a `secret` state), `ReadOnly`, `MaximumLength`. The numeric kinds only accept digits, sign and separator and take `Minimum` and `Maximum`, but `Value` stays text, so read it with `ToInteger` or `ToNumber`. | `Change(value)`, `Submit(value)` |
| `TextArea` | `Placeholder` | as `Input`, plus `Rows` | `Change(value)` |
| `CheckBox` | `Label` | `Checked` (two-way) | `Change(checked)` |
| `Switch` | `Label` | `Checked` (two-way) | `Change(checked)` |
| `Slider` | none | `Value` (two-way), `Minimum`, `Maximum`, `Step` | `Change(value)` |
| `Dropdown` | `Placeholder` | `Items` (a list of values, or of `DropdownOption(value, label)` records), `Value` (two-way) | `Change(value)` |
| `DatePicker` | none | `Value` (two-way, Unix milliseconds at the start of the chosen local day, or `null`), `Minimum`, `Maximum`, `Clearable` (default true, lets the user empty it) | `Change(value)` |
| `Progress` | `Value` | `Value` between `Minimum` (default 0) and `Maximum` (default 1), or `null` for indeterminate, with `Minimum` and `Maximum` as properties like a `Slider`'s, `Variant` (a `ProgressVariant`, default `ProgressVariant.Bar`). The fill uses `Color`. | |
| `Image` | `Source` | `Source` (path), `Fit` (an `ImageFit`, default `ImageFit.Contain`) | |
| `ListView` | none | `Items`, `ItemHeight` (required), `SelectedIndex` (two-way), `ItemKey` (function from item to key) | `Select(index)` |
| `TableView` | none | `Items`, `RowHeight` (default 28), `SelectedIndex` (two-way), `Sortable` (default true), `Striped` (default false), `SortColumn` and `SortDirection` (readable and two-way). `SelectedIndex` counts in `Items` order, whatever the display order, and is `null` when nothing is selected. The ref also has `SelectedItem`. Children are `TableColumn` nodes. | `Select(index)`, `SortChange(columnIndex, direction)` |
| `Canvas` | none | none | `Draw(canvas)`, `TextInput(text)`, `Composition(text)` |

Details:

- A `Button` with child nodes uses them instead of its label.
- `Dropdown` and `ListView` show an item with `ToText`, so an enumeration member shows its name. Use `DropdownOption(value, label)` for any other label.
- `Input` and `TextArea` support IME composition, selection, clipboard shortcuts and undo. `Change` fires for edits made by the user or by `Automation`, never for assignments made by the script. Ref members: `Value`, `SelectAll()`, `Selection` (`[start, end]`).
- `Image` decodes PNG, JPEG, WebP, GIF (first frame) and BMP. Relative paths resolve against the directory of the file that declares the node. An unreadable image renders a placeholder and logs a warning once.
- `ListView` virtualizes its content: only visible rows exist as nodes. Each row is produced by an `item` template inside the list:

```
ListView
  Items: files
  ItemHeight: 28
  SelectedIndex <=> current

  item(file, index)
    Row
      Gap: 8
      Text(file.Name)
      Spacer
      Text "{file.Size}"
        Color: Theme.TextMuted
```

- `TableView` is the way to show tabular data (a list of records or maps) with sorting and selection. Each `TableColumn` has the primary argument `Header` and the properties `Value` (a function from a row to the displayed value, required unless there is a `cell` template), `SortKey` (a function; defaults to `Value`), `Width` (default `SizeMode.Automatic`) and `TextAlign`. A `cell(line, index)` template inside the column builds custom nodes for the cell. Numbers sort numerically, text sorts alphabetically without regard to case, `null` sorts last, and when a column mixes types, numbers sort before text. Values read from Csv are text, so a numeric column needs `SortKey: line => ToNumber(line.Get("size"), 0)`. Rows are virtualized.

```
TableView
  Items: disks
  Sortable: true

  TableColumn "Mount"
    Value: disk => disk.Mount

  TableColumn "Used"
    Value: disk => Format.Bytes(disk.Used)
    SortKey: disk => disk.Used
    TextAlign: TextAlignment.Right
```

### Style parts

A style, a type style or a node body styles a part by naming it alone on a line with an indented property block (see the language's styling section). Every widget has the parts listed here, and the state blocks `Hover`, `Pressed`, `Focused`, `Disabled` and `Selected` can be nested inside a part.

| Widget | Parts |
| --- | --- |
| `Button` | `Label` |
| `CheckBox` | `Box`, `Mark`, `Label` |
| `Switch` | `Track`, `Thumb`, `Label` |
| `Slider` | `Track`, `Fill`, `Thumb` |
| `Progress` | `Track`, `Fill` |
| `Input`, `TextArea` | `Placeholder`, `Caret`, `Selection` |
| `Dropdown` | `Arrow`, `Popup`, `Item` |
| `DatePicker` | `Popup`, `Day` |
| `TabView` | `Header`, `Tab`, `Panel` |
| `TableView` | `Header`, `Row`, `Cell` |
| `ListView` | `Row` |
| `ScrollView` | `Track`, `Thumb` |
| `Splitter` | `Handle` |
| `MenuBar`, `Menu`, `ContextMenu` | `Item`, `Popup`, `Separator` |
| `TitleBar` | `Title`, `Button` |
| `Window` | `Client` (the area inside the frame) |

### Menus

Menus are built from nodes and can appear as a window's `MenuBar`, a `ContextMenu` on any node, or in a `tray`. `for`, `if` and `match` work inside them like in any node body.

| Node | Primary argument | Notes |
| --- | --- | --- |
| `MenuBar` | none | A direct child of a window, outside the layout. Contains `Menu` nodes. |
| `Menu` | `Title` | Contains `MenuItem`, `Separator` and nested `Menu` nodes. |
| `MenuItem` | `Label` | Properties `Checked`, `Enabled`, `Icon`. Event `Click`. May contain a `shortcut`: its body is also what clicking the item does, the key is bound while the window is focused and shown beside the label, and `Enabled: false` disables both. |
| `Separator` | none | A divider line. |
| `ContextMenu` | none | A child of any node. Contains the same items as `Menu`. Opens on right-click or the menu key. |

```
MenuBar
  Menu "File"
    MenuItem "Open"
      shortcut Key.O with ModifierKey.Control => OpenDocument()
    MenuItem "Save"
      shortcut Key.S with ModifierKey.Control => SaveDocument()
    Separator
    MenuItem "Quit"
      on Click => Exit()
```

### Canvas drawing

The `Draw` handler is a tracking context: it reruns when any state it reads changes, and the canvas is redrawn. It must be synchronous. Ref method `Invalidate()` forces a redraw. The canvas argument has `Width`, `Height` and:

| Method | Description |
| --- | --- |
| `FillRectangle(x, y, width, height, color)`, `StrokeRectangle(x, y, width, height, color, lineWidth = 1)` | Rectangles. |
| `FillRoundedRectangle(x, y, width, height, radius, color)` | Filled rounded rectangle. |
| `FillCircle(centerX, centerY, radius, color)`, `StrokeCircle(centerX, centerY, radius, color, lineWidth = 1)` | Circles. |
| `DrawLine(fromX, fromY, toX, toY, color, lineWidth = 1)` | Line segment. |
| `DrawPolyline(points, color, lineWidth = 1)`, `FillPolygon(points, color)` | `points` is a list of `[x, y]`. |
| `DrawText(x, y, text, color, fontSize = 14, font = null, bold = false, italic = false)` | Draws text with its top left at the point. `font` is a family name or a list of names tried in order. |
| `MeasureText(text, fontSize = 14, font = null, bold = false, italic = false)` | Returns `[width, lineHeight]` in pixels of the text drawn with those arguments. |
| `DrawImage(path, x, y, width = null, height = null)` | Draws an image. |
| `Clip(x, y, width, height)` | Restricts drawing until the matching `Restore()`. |
| `Save()`, `Restore()`, `Translate(x, y)`, `Scale(scaleX, scaleY = null)` | Transform stack. |

A canvas with a `TextInput` handler takes text input: it receives the committed text of the keyboard or an input method in `TextInput(text)` and the pending input method text in `Composition(text)` (empty when it ends), `Tab` is delivered to its `KeyDown` instead of moving the focus, and Ctrl combinations produce key events only, no text.

### Style values

- `Shadow`: a `Shadow(x, y, blur, spread, color)` record, such as `Shadow(X: 0, Y: 2, Blur: 6, Spread: 0, Color: #00000040)`, or a list of them.
- `Cursor`: a `CursorShape`.
- `FontWeight`: a `FontWeight` member or a number from 100 to 900. `FontStyle`: a `FontStyle`. `TextAlign`: a `TextAlignment`. `TextDecoration`: a `TextDecoration`.
- `Font`: a family name or a list of family names tried in order. `Theme.Font` and `Theme.MonospaceFont` name the defaults. Missing glyphs fall back through the system font configuration.
- `LineHeight`: a multiplier of the font size.

### Theme tokens

Every theme provides these tokens, and a derived theme overrides any of them:

| Token | Meaning |
| --- | --- |
| `Background` | Window background. |
| `Surface`, `SurfaceAlternate` | Raised panels and inputs. |
| `Text`, `TextMuted` | Foreground colors. |
| `Accent`, `AccentText` | Primary action color and the text on it. |
| `Border` | Default border and divider color. |
| `Danger`, `Warning`, `Success` | Status colors. |
| `CornerRadius` | Default corner radius. |
| `Spacing` | Base spacing unit. |
| `FontSize` | Base font size. |
| `Font`, `MonospaceFont` | Default and monospace families. |

## Protected names

A top-level PascalCase declaration (an entity, function, record or enumeration) with one of these names is error `E0402`. `ctrl docs --names` prints the current list.

- **Namespaces:** `Math`, `Time`, `Format`, `Json`, `Yaml`, `Toml`, `Csv`, `Xml`, `Base64`, `Hash`, `Uuid`, `Url`, `RegularExpression`, `Database`, `Http`, `Storage`, `FileSystem`, `Path`, `System`, `Environment`, `Process`, `Console`, `Runtime`, `UserInterface`, `Desktop`, `Accessibility`, `Dbus`, `Automation`, `Task`, `Log`, `Color`, `Theme`, `DataStore`, `Sessions`, `Agents`, `Providers`, `Questions`, `Setup`, `FirstRun`, `Boot`, `Tour`, `Markdown`.
- **Globals:** `Print`, `Dump`, `TypeOf`, `ToText`, `ToInteger`, `ToNumber`, `Range`, `Map`, `Set`, `Error`, `Assert`, `AssertEqual`, `AssertThrows`, `Exit`, `Retry`, `LinearGradient`, `Untrack`, `OnCleanup`, `Dark`, `Light`.
- **Types:** `Null`, `Condition`, `Integer`, `Number`, `Text`, `Duration`, `Percent`, `List`, `Range`, `Bytes`, `Function`, `Command`, `Any`, and every handle and record named in this document.
- **Widgets:** `Row`, `Column`, `Stack`, `Grid`, `ScrollView`, `Splitter`, `TabView`, `Tab`, `TitleBar`, `Spacer`, `Divider`, `Text`, `Button`, `Input`, `TextArea`, `CheckBox`, `Switch`, `Slider`, `Dropdown`, `DatePicker`, `Progress`, `Image`, `ListView`, `TableView`, `TableColumn`, `Canvas`, `MenuBar`, `Menu`, `MenuItem`, `Separator`, `ContextMenu`.
- **Enumerations:** every one in the table at the end of this document.

Everything else is free, including `Item`, `Entry`, `Windows`, `Date`, `Category` and `Visible`. Property names, member names and parameter names of built-ins are never protected, because they are only written in positions where no declaration can collide (`Visible: Expression`, `value.Length`, `timeout: 5Seconds`).

## Permissions

An `application` entity that declares `Permissions` limits the script to what it lists. Everything not named here needs no permission, including `Storage`, `persisted` states, notifications, displays, `Process.FindExecutable`, `Desktop.GetDoNotDisturb` and `Desktop.SetDoNotDisturb`, the system information functions, `Format`, the data formats applied to text, and `Task`, `Log` and `Automation`.

| Permission | Covers |
| --- | --- |
| `Shell` | `Process.*`, `Terminal.Open`, `System.SendSignal`, `System.Open` |
| `ReadFiles` | `FileSystem` reads and listings, the `ReadFile` functions of each data format, `Database.Open`, `Hash.ComputeFile` |
| `WriteFiles` | `FileSystem` writes, copies, moves and removals, the `WriteFile` functions, `Http.Download`, `Database.Open` and writes through a `Database` |
| `RunScripts` | `Runtime.Start`, `Runtime.Execute` |
| `ClipboardRead` | `Desktop.Clipboard.Read` |
| `ClipboardWrite` | `Desktop.Clipboard.Write`, `Desktop.Clipboard.Clear` |
| `Environment` | `Environment.*` |
| `Network` | `Http.*` |
| `Dbus` | `Dbus.*` |
| `ReadWindows` | `Desktop.Windows`, `FindWindow`, `FindApplication`, `Desktop.PointerPosition`, and every read through `Accessibility` (finding elements, their names, roles and text) |
| `ControlWindows` | `Desktop.FocusWindow`, `CloseWindow`, `MinimizeWindow`, `MaximizeWindow`, `RestoreWindow`, `MoveWindow`, `Desktop.Launch` |
| `ControlInput` | `Desktop.SendKey`, `TypeText`, the pointer functions, and every action through `Accessibility` (`Click`, `Toggle`, `Select`, `Focus`, `SetText`). Typing into a terminal runs commands, so this permission is equivalent to `Shell` and is shown in red in approvals |
| `CaptureScreen` | `Desktop.Screenshot` |
| `GlobalHotkeys` | `Desktop.RegisterHotkey` |
| `ReadProcesses` | `System.Processes` |
| `ReadStore` | `DataStore.Get`, `Exists`, `Keys`, `Watch`, reading a collection, and the reads of `shared` states |
| `WriteStore` | `DataStore.Set`, `Remove`, `Update`, `Transaction`, writing a collection, and the writes of `shared` states |
| `Power` | `System.Lock`, `System.Suspend`, `System.PowerOff`, `System.Reboot` |
| `Compositor` | `Compositor.*`: raw commands to the Auto System compositor, its events and window thumbnails. Commands inject input, capture the screen and control every window, so this permission is equivalent to `Shell` and is shown in red in approvals |
| `Agents` | `Sessions.*`, `Agents.*`, `Providers.*`, `Questions.*`, `Setup.*`, `FirstRun.*`, `Boot.*` and `Tour.*`: the agent's sessions, credentials, questions and the first run. A session's agent runs commands as the user, so this permission is equivalent to `Shell` and is shown in red in approvals |

### How permissions are enforced

Permissions are ceilings, and nothing widens one silently.

- **Escalations are closed.** A script cannot reach a bigger permission through a smaller one. A child started with `Runtime.Start` or `Runtime.Execute` gets the intersection of the parent's permissions and its own declared ones, so a script cannot start something more privileged than itself. `Desktop.Launch` takes only an identifier from `Desktop.Applications()` and uses the desktop entry's own command. `ControlInput` is equivalent to `Shell`, and so is a `Dbus` call to a service that runs programs.
- **Protected locations.** Writes by `FileSystem`, `Database` and `Http.Download` to the runtime's configuration, state and library folders, to every trusted directory, to autostart and `.desktop` locations and to shell start-up files need `Shell`. Writing any `.ctrl` file also needs `RunScripts`. Reading `~/.ssh`, `~/.gnupg`, keyrings, browser profiles and the runtime's own state also needs `Shell`.
- **Scoped file access.** `application` `Paths` (a list of folders) limits `ReadFiles` and `WriteFiles` to those folders, checked on the resolved path with symbolic links followed. Without it the permissions cover the user's files outside the protected locations.
- **Real machine in tests.** Under `ctrl test`, functions that need `Shell`, `ControlWindows`, `ControlInput`, `Dbus`, `ClipboardWrite`, `Power`, `Compositor`, `Agents` or `Network` throw `PermissionError` unless the test stubs them, or `ctrl test --live` is used.
- **Headless runtimes** deny `ControlInput`, `CaptureScreen`, `ClipboardRead`, `ClipboardWrite`, `GlobalHotkeys`, `Power`, `Compositor`, `Agents` and the session bus unless started with `--allow`, so a script under development cannot act on the user's real session.

## Enumerations

Built-in enumerations behave exactly like enumerations declared in a script (`Alignment.Center`, `Page.Overview`): members are compared by identity, convert with `ToText`, and are listed by `Members()`.

| Enumeration | Members | Used by |
| --- | --- | --- |
| `Alignment` | `Start`, `Center`, `End`, `Stretch` | `Align`, `AlignSelf` |
| `Justification` | `Start`, `Center`, `End`, `SpaceBetween`, `SpaceAround`, `SpaceEvenly` | `Justify` |
| `PositionMode` | `Relative`, `Absolute` | `Position` |
| `OverflowMode` | `Visible`, `Hidden` | `Overflow` |
| `SizeMode` | `Automatic` | `Width`, `Height`, `Basis` and other lengths |
| `Orientation` | `Horizontal`, `Vertical` | `Splitter` |
| `TextAlignment` | `Left`, `Center`, `Right` | `TextAlign` |
| `TextDecoration` | `None`, `Underline`, `Strikethrough` | `TextDecoration` |
| `FontWeight` | `Thin` (100), `Light` (300), `Normal` (400), `Medium` (500), `SemiBold` (600), `Bold` (700), `Black` (900) | `FontWeight` |
| `FontStyle` | `Normal`, `Italic` | `FontStyle` |
| `CursorShape` | `Default`, `Pointer`, `Text`, `Move`, `NotAllowed`, `Grab`, `Crosshair`, `ResizeHorizontal`, `ResizeVertical`, `Wait` | `Cursor` |
| `Easing` | `Linear`, `EaseIn`, `EaseOut`, `EaseInOut` | `Transition` |
| `WindowKind` | `Normal`, `Dialog`, `Popup`, `Tool` | window `Kind` |
| `ButtonVariant` | `Default`, `Primary`, `Flat`, `Danger` | `Button` `Variant` |
| `ProgressVariant` | `Bar`, `Spinner` | `Progress` `Variant` |
| `ImageFit` | `Contain`, `Cover`, `Fill`, `None` | `Image` `Fit` |
| `ScrollAxis` | `Vertical`, `Horizontal`, `Both` | `ScrollView` `Axis` |
| `ScrollbarVisibility` | `Automatic`, `Always`, `Hidden` | `ScrollView` `ScrollbarVisibility` |
| `SortDirection` | `Ascending`, `Descending` | `TableView` `SortChange` |
| `MouseButton` | `Left`, `Right`, `Middle` | pointer events, `Desktop.ClickPointer` |
| `ModifierKey` | `Control`, `Shift`, `Alternate`, `Super` | `Modifiers`, shortcuts |
| `Key` | see Key names | key events, shortcuts, `Desktop.SendKey`, `Automation.PressKey` |
| `DialogButton` | `Okay`, `Cancel`, `Yes`, `No`, `Save`, `Discard`, `Close`, `Retry` | `UserInterface.Dialog.Message` |
| `InstanceStatus` | `Starting`, `Running`, `Stopped`, `Failed` | `Instance.Status` |
| `FileChangeKind` | `Created`, `Changed`, `Deleted`, `Renamed` | `FileSystem.Watch` |
| `Signal` | `Interrupt`, `Hangup`, `Terminate`, `Kill`, `Stop`, `Continue` | `Process.Kill`, `System.SendSignal`, process results |
| `HttpMethod` | `Get`, `Post`, `Put`, `Patch`, `Delete`, `Head` | `Http.Send` |
| `HashAlgorithm` | `Md5`, `Sha1`, `Sha256`, `Sha512` | `Hash.Compute` |
| `NotificationUrgency` | `Low`, `Normal`, `Critical` | `Desktop.Notify` |
| `DesktopCapability` | `ListWindows`, `ControlWindows`, `SendInput`, `CaptureScreen`, `GlobalHotkeys`, `Accessibility`, `TrayIcon`, `Notifications`, `Clipboard`, `DoNotDisturb` | `Desktop.Supports` |
| `SessionKind` | `AutoSystem`, `X11`, `Wayland`, `Headless` | `Desktop.SessionKind` |
| `AccessibleRole` | `Window`, `Dialog`, `Button`, `CheckBox`, `RadioButton`, `TextField`, `Label`, `Menu`, `MenuItem`, `List`, `ListItem`, `Table`, `TableCell`, `Tab`, `TabPanel`, `Slider`, `ComboBox`, `Link`, `ToolBar`, `StatusBar`, `Panel`, `Image`, `ScrollBar`, `Tree`, `TreeItem`, `Document`, `Terminal` | `Accessibility`, `AccessibleElement.Role` |
| `MessageBus` | `Session`, `System` | `Dbus` |
| `Permission` | `Shell`, `ReadFiles`, `WriteFiles`, `RunScripts`, `ClipboardRead`, `ClipboardWrite`, `Environment`, `Network`, `Dbus`, `ReadWindows`, `ControlWindows`, `ControlInput`, `CaptureScreen`, `GlobalHotkeys`, `ReadProcesses`, `ReadStore`, `WriteStore`, `Power`, `Compositor`, `Agents` | `application` `Permissions` |
| `ErrorKind` | `TypeError`, `ValueError`, `IndexError`, `ReferenceError`, `ArithmeticError`, `MatchError`, `StackError`, `CycleError`, `ParseError`, `InputOutputError`, `ProcessError`, `PermissionError`, `TimeoutError`, `CancelledError`, `NetworkError`, `DatabaseError`, `UnsupportedError`, `NotFoundError`, `AssertionError`, `UserError` | `Error.Kind` |
| `LogLevel` | `Debug`, `Information`, `Warning`, `Error`, `Print` | `LogEntry.Level` |
| `TimeFormat` | `Iso8601`, `Date`, `Time`, `DateTime`, `FileName` (`2026-11-21_14-30-05`), `Rfc1123` | `Time.Format`, `Time.Parse` |
| `KeyStyle` | `AsWritten`, `LowerCamelCase`, `SnakeCase`, `KebabCase` | Serialization and `ToMap` |
| `ExitCode` | `Success` (0), `Failure` (1), `UsageError` (64), `Unavailable` (69), `PermissionDenied` (77) | `Exit`, the result of `Main`. `Unavailable` means a required service could not be reached and `PermissionDenied` that approval or a permission was refused |
| `InputKind` | `Text`, `Integer`, `Decimal` | `Input` `Kind` |
| `DesktopEnvironment` | `Gnome`, `Kde`, `Xfce`, `Cinnamon`, `Mate`, `Sway`, `Hyprland`, `AutoSystem`, `Other` | `Desktop.Environment` |
| `WindowButton` | `Minimize`, `Maximize`, `Close` | `TitleBar` `Buttons` |
| `StoreChangeKind` | `Set`, `Removed` | `StoreChange.Kind` |
| `Platform` | `Linux` | `System.Platform` |
| `Architecture` | `X64`, `Arm64` | `System.Architecture` |
| `Weekday` | `Sunday`, `Monday`, `Tuesday`, `Wednesday`, `Thursday`, `Friday`, `Saturday` | `TimeParts` |
