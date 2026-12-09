#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the host layer runs on

namespace Markwardt.ControlScript;

/// <summary>
/// The machine-wide key-value store of one runtime: one SQLite file in write-ahead mode shared by every instance. Values are Json text, and every write gets a version so that readers can commit conditionally.
/// </summary>
internal interface IDataStore : IAsyncDisposable
{
    /// <summary>
    /// Reads one key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>The entry, or <see langword="null" /> when the key has no value.</returns>
    ValueTask<StoreEntry?> Get(string key, CancellationToken cancellation = default);

    /// <summary>
    /// Lists the entries whose key starts with a prefix.
    /// </summary>
    /// <param name="prefix">The prefix, empty for everything.</param>
    /// <param name="insertionOrder">Whether to order by when keys were first added instead of by key.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>The entries.</returns>
    ValueTask<IReadOnlyList<StoreEntry>> List(string prefix, bool insertionOrder = false, CancellationToken cancellation = default);

    /// <summary>
    /// Applies writes atomically, after checking that the reads they depend on are unchanged, and announces the changes on the feed.
    /// </summary>
    /// <param name="commit">The reads and writes.</param>
    /// <param name="writer">The instance that writes.</param>
    /// <param name="cancellation">Cancels the commit.</param>
    /// <returns>Whether it was applied, and what changed.</returns>
    ValueTask<StoreCommitResult> Commit(StoreCommit commit, string writer, CancellationToken cancellation = default);
}

/// <summary>
/// The default store on SQLite, created on first use with mode <c>0600</c>.
/// </summary>
/// <param name="paths">Where the store file lives.</param>
/// <param name="feed">Receives every change after it is durable.</param>
internal sealed class SqliteDataStore(IStorePaths paths, IStoreChangeFeed feed) : IDataStore
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private SqliteConnection? connection;
    private bool disposed;

    private ScriptException Failure(Exception exception)
        => ScriptException.DatabaseError($"The data store failed: {exception.Message}", MapValue.Of([new("Message", exception.Message)]));

    private async ValueTask<SqliteConnection> Open(CancellationToken cancellation = default)
    {
        if (disposed)
        {
            throw ScriptException.DatabaseError("The data store is closed");
        }

        if (connection is not null)
        {
            return connection;
        }

        string file = paths.StoreFile;
        string folder = Path.GetDirectoryName(file)!;
        Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        if (!File.Exists(file))
        {
            using FileStream created = new(file, new FileStreamOptions { Mode = FileMode.OpenOrCreate, Access = FileAccess.Write, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite });
        }

        SqliteConnection opened = new(new SqliteConnectionStringBuilder { DataSource = file, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false }.ToString());
        await opened.OpenAsync(cancellation);
        opened.EnableExtensions(false);
        foreach (string statement in new[]
        {
            "PRAGMA busy_timeout = 10000",
            "PRAGMA journal_mode = WAL",
            "PRAGMA synchronous = NORMAL",
            "CREATE TABLE IF NOT EXISTS store (id INTEGER PRIMARY KEY AUTOINCREMENT, key TEXT NOT NULL UNIQUE, value TEXT NOT NULL, version INTEGER NOT NULL, writer TEXT NOT NULL, modified INTEGER NOT NULL)",
            "CREATE TABLE IF NOT EXISTS meta (name TEXT PRIMARY KEY NOT NULL, counter INTEGER NOT NULL)",
            "INSERT OR IGNORE INTO meta (name, counter) VALUES ('version', 0)",
        })
        {
            await using SqliteCommand command = opened.CreateCommand();
            command.CommandText = statement;
            await command.ExecuteNonQueryAsync(cancellation);
        }

        connection = opened;
        return opened;
    }

    private async ValueTask<T> Locked<T>(Func<SqliteConnection, ValueTask<T>> work, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            return await work(await Open(cancellation));
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            throw Failure(exception);
        }
        finally
        {
            gate.Release();
        }
    }

    private async ValueTask<object?> Scalar(SqliteConnection database, string sql, IReadOnlyList<(string Name, object Value)> parameters, CancellationToken cancellation = default)
    {
        await using SqliteCommand command = database.CreateCommand();
        command.CommandText = sql;
        foreach ((string name, object value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return await command.ExecuteScalarAsync(cancellation);
    }

    private async ValueTask Run(SqliteConnection database, string sql, CancellationToken cancellation = default)
    {
        await using SqliteCommand command = database.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellation);
    }

    /// <inheritdoc />
    public ValueTask<StoreEntry?> Get(string key, CancellationToken cancellation = default)
        => Locked<StoreEntry?>(async database =>
        {
            await using SqliteCommand command = database.CreateCommand();
            command.CommandText = "SELECT value, version FROM store WHERE key = @key";
            command.Parameters.AddWithValue("@key", key);
            await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellation);
            return await reader.ReadAsync(cancellation) ? new StoreEntry { Key = key, Json = reader.GetString(0), Version = reader.GetInt64(1) } : null;
        }, cancellation);

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<StoreEntry>> List(string prefix, bool insertionOrder = false, CancellationToken cancellation = default)
        => Locked<IReadOnlyList<StoreEntry>>(async database =>
        {
            await using SqliteCommand command = database.CreateCommand();
            command.CommandText = $"SELECT key, value, version FROM store WHERE substr(key, 1, length(@prefix)) = @prefix ORDER BY {(insertionOrder ? "id" : "key")}";
            command.Parameters.AddWithValue("@prefix", prefix);
            await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellation);
            List<StoreEntry> entries = [];
            while (await reader.ReadAsync(cancellation))
            {
                entries.Add(new StoreEntry { Key = reader.GetString(0), Json = reader.GetString(1), Version = reader.GetInt64(2) });
            }

            return entries;
        }, cancellation);

    /// <inheritdoc />
    public async ValueTask<StoreCommitResult> Commit(StoreCommit commit, string writer, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            SqliteConnection database = await Open(cancellation);
            await Run(database, "BEGIN IMMEDIATE", cancellation);
            List<StoreChangeEvent> changes = [];
            try
            {
                foreach (StoreRead read in commit.Reads)
                {
                    object? seen = await Scalar(database, "SELECT version FROM store WHERE key = @key", [("@key", read.Key)], cancellation);
                    long? current = seen is long version ? version : null;
                    if (current != read.Version)
                    {
                        await Run(database, "ROLLBACK", cancellation);
                        return new StoreCommitResult(false, []);
                    }
                }

                long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                foreach (StoreWrite write in commit.Writes)
                {
                    if (write.Json is null)
                    {
                        await using SqliteCommand delete = database.CreateCommand();
                        delete.CommandText = "DELETE FROM store WHERE key = @key";
                        delete.Parameters.AddWithValue("@key", write.Key);
                        if (await delete.ExecuteNonQueryAsync(cancellation) > 0)
                        {
                            changes.Add(new StoreChangeEvent { Key = write.Key, Kind = "Removed", Writer = writer });
                        }

                        continue;
                    }

                    long next = Convert.ToInt64(await Scalar(database, "UPDATE meta SET counter = counter + 1 WHERE name = 'version' RETURNING counter", [], cancellation), CultureInfo.InvariantCulture);
                    await using SqliteCommand upsert = database.CreateCommand();
                    upsert.CommandText = "INSERT INTO store (key, value, version, writer, modified) VALUES (@key, @value, @version, @writer, @modified) ON CONFLICT(key) DO UPDATE SET value = excluded.value, version = excluded.version, writer = excluded.writer, modified = excluded.modified";
                    upsert.Parameters.AddWithValue("@key", write.Key);
                    upsert.Parameters.AddWithValue("@value", write.Json);
                    upsert.Parameters.AddWithValue("@version", next);
                    upsert.Parameters.AddWithValue("@writer", writer);
                    upsert.Parameters.AddWithValue("@modified", now);
                    await upsert.ExecuteNonQueryAsync(cancellation);
                    changes.Add(new StoreChangeEvent { Key = write.Key, Kind = "Set", Json = write.Json, Writer = writer });
                }

                await Run(database, "COMMIT", cancellation);
            }
            catch
            {
                try
                {
                    await Run(database, "ROLLBACK", CancellationToken.None);
                }
                catch (SqliteException)
                {
                }

                throw;
            }

            feed.Publish(changes);
            return new StoreCommitResult(true, changes);
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            throw Failure(exception);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await gate.WaitAsync();
        try
        {
            disposed = true;
            if (connection is not null)
            {
                await connection.DisposeAsync();
                connection = null;
            }
        }
        finally
        {
            gate.Release();
        }
    }
}
