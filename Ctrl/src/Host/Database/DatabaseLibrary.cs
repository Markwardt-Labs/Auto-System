namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Database</c> namespace and handle.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="factory">Opens databases.</param>
internal sealed class DatabaseLibrary(IInstanceContextAccessor accessor, IDatabaseFactory factory) : IBuiltinLibrary
{
    private readonly Regex vacuumInto = new(@"\bVACUUM\s+(?:\w+\s+)?INTO\s+(?:'((?:[^']|'')*)'|(.*))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline, TimeSpan.FromSeconds(2));

    private string? Check(string sql)
    {
        Match match = vacuumInto.Match(sql);
        if (!match.Success)
        {
            return null;
        }

        IInstanceContext context = accessor.Current;
        if (!match.Groups[1].Success)
        {
            throw ScriptException.DatabaseError("VACUUM INTO needs a literal file path", MapValue.Of([new("Sql", sql)]));
        }

        string path = Path.GetFullPath(match.Groups[1].Value.Replace("''", "'", StringComparison.Ordinal), context.WorkingDirectory);
        context.Permissions.RequireWrite(path, "Vacuuming into");
        return match.Groups[1].Value.Replace("''", "'", StringComparison.Ordinal);
    }

    private async ValueTask<TResult> Run<TResult>(BoundArguments arguments, Func<IDatabaseConnection, ValueTask<TResult>> work)
    {
        string? permitted = Check(arguments.Text(0));
        IDatabaseConnection connection = arguments.Self<DatabaseValue>().Connection;
        connection.PermitAttach(permitted);
        try
        {
            return await work(connection);
        }
        finally
        {
            connection.PermitAttach(null);
        }
    }

    private ScriptValue Convert(MapValue row, RecordType record)
    {
        MapValue converted = MapValue.Of(row.Entries);
        foreach (RecordField field in record.Fields)
        {
            ScriptType type = field.Type.Kind == ScriptTypeKind.Nullable && field.Type.Element is ScriptType inner ? inner : field.Type;
            KeyValuePair<string, ScriptValue>? column = row.Entries.Where(pair => string.Equals(pair.Key, field.Name, StringComparison.OrdinalIgnoreCase)).Cast<KeyValuePair<string, ScriptValue>?>().FirstOrDefault();
            if (type.Kind == ScriptTypeKind.Condition && column is { Value: IntegerValue { Value: 0 or 1 } integer })
            {
                converted.Entries[column.Value.Key] = ConditionValue.Of(integer.Value == 1);
            }
        }

        return record.FromMap(converted);
    }

    private ScriptValue Rows(IEnumerable<MapValue> rows, ScriptValue into)
        => into switch
        {
            NullValue => ListValue.Of(rows),
            RecordType record => ListValue.Of(rows.Select(row => Convert(row, record))),
            _ => throw ScriptException.TypeError($"'into' must be a record type but is {into.TypeName}"),
        };

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Database";
        registry.FunctionTaskSlot(owner, "Open(path)", "Opens or creates a database file and returns a Database handle.", async (arguments, _) =>
        {
            IInstanceContext context = accessor.Current;
            string path = Path.GetFullPath(arguments.Text(0), context.WorkingDirectory);
            context.Permissions.RequireRead(path, "Opening the database");
            context.Permissions.RequireWrite(path, "Opening the database");
            DatabaseValue database = new(factory.Open(path), context.Resources);
            context.Resources.Track(database);
            return await ValueTask.FromResult<ScriptValue>(database);
        }, true, "ReadFiles");
        registry.FunctionSlot(owner, "OpenInMemory()", "Opens a database that disappears with the instance.", _ =>
        {
            IInstanceContext context = accessor.Current;
            DatabaseValue database = new(factory.OpenInMemory(), context.Resources);
            context.Resources.Track(database);
            return database;
        });
        registry.FunctionSlot(owner, "Raw(text)", "Marks SQL text that is deliberately dynamic.", arguments => arguments.Text(0));

        registry.MethodTaskSlot("Database", "Query(sql, parameters = [], into = null)", "Runs a query and returns a list of maps, or of records with into.", async (arguments, cancellation) =>
        {
            return Rows(await Run(arguments, connection => connection.Query(arguments.Text(0), arguments[1], cancellation)), arguments[2]);
        });
        registry.MethodTaskSlot("Database", "QueryOne(sql, parameters = [])", "The first row as a map, or null.", async (arguments, cancellation) =>
        {
            IReadOnlyList<MapValue> rows = await Run(arguments, connection => connection.Query(arguments.Text(0), arguments[1], cancellation));
            return rows.Count > 0 ? rows[0] : NullValue.Instance;
        });
        registry.MethodTaskSlot("Database", "Scalar(sql, parameters = [])", "The first column of the first row, or null.", async (arguments, cancellation) =>
        {
            IReadOnlyList<MapValue> rows = await Run(arguments, connection => connection.Query(arguments.Text(0), arguments[1], cancellation));
            return rows.Count > 0 && rows[0].Count > 0 ? rows[0].Entries.Values.First() : NullValue.Instance;
        });
        registry.MethodTaskSlot("Database", "Execute(sql, parameters = [])", "Runs a statement and returns the number of affected rows.", async (arguments, cancellation) =>
        {
            return await Run(arguments, connection => connection.Execute(arguments.Text(0), arguments[1], cancellation));
        });
        registry.MethodTaskSlot("Database", "LastInsertedKey()", "The key generated by the last insert.", async (arguments, cancellation) => await arguments.Self<DatabaseValue>().Connection.LastInsertedKey(cancellation));
        registry.MethodTaskSlot("Database", "Transaction(action)", "Runs the function in a transaction, committing when it returns and rolling back when it throws.", async (arguments, cancellation) =>
        {
            IScriptCallable action = arguments.Callable(0);
            return await arguments.Self<DatabaseValue>().Connection.Transaction(async () => await action.Invoke(CallArguments.Empty, cancellation), cancellation);
        });
        registry.MethodTaskSlot("Database", "Close()", "Closes the database.", async (arguments, _) =>
        {
            await arguments.Self<DatabaseValue>().DisposeAsync();
            return NullValue.Instance;
        });
    }
}
