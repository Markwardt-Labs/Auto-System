namespace Markwardt.ControlScript.Tests;

[System.Runtime.Versioning.SupportedOSPlatform("linux")]
public sealed class DatabaseIntegrationTests : IDisposable
{
    public DatabaseIntegrationTests()
        => context = fixture.Context();

    private readonly HostFixture fixture = new();
    private readonly IInstanceContext context;

    public void Dispose()
        => fixture.Dispose();

    private Task<ScriptValue> Open(string path)
        => fixture.Call(context, "Database", "Open", V.S(path));

    private Task<ScriptValue> Call(ScriptValue database, string name, params ScriptValue[] arguments)
        => fixture.Method(context, database, name, arguments);

    private async Task<ScriptValue> Memory()
    {
        ScriptValue database = await fixture.Call(context, "Database", "OpenInMemory");
        await Call(database, "Execute", V.S("CREATE TABLE expense (Id INTEGER PRIMARY KEY, Title TEXT NOT NULL, Amount REAL, Paid INTEGER, Note TEXT, Data BLOB)"));
        return database;
    }

    [Fact]
    public async Task OpenCreatesParentFoldersAndAPrivateFile()
    {
        string path = fixture.Folder.Combine("work", "deep", "er", "data.db");
        ScriptValue database = await Open(path);
        Assert.Equal("Database", database.TypeName);
        await Call(database, "Execute", V.S("CREATE TABLE t (a INTEGER)"));
        await Call(database, "Close");
        Assert.True(File.Exists(path));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
        ScriptValue again = await Open(path);
        V.Eq(V.S("t"), await Call(again, "Scalar", V.S("SELECT name FROM sqlite_master WHERE type = 'table'")));
    }

    [Fact]
    public async Task DataSurvivesCloseAndReopen()
    {
        string path = fixture.Folder.Combine("work", "keep.db");
        ScriptValue database = await Open(path);
        await Call(database, "Execute", V.S("CREATE TABLE t (a TEXT)"));
        await Call(database, "Execute", V.S("INSERT INTO t VALUES (?)"), V.Strings("persisted"));
        await Call(database, "Close");
        ScriptValue again = await Open(path);
        V.Eq(V.S("persisted"), await Call(again, "Scalar", V.S("SELECT a FROM t")));
    }

    [Fact]
    public async Task QueryReturnsMapsKeyedByColumnWithTypedValues()
    {
        ScriptValue database = await Memory();
        await Call(database, "Execute", V.S("INSERT INTO expense (Title, Amount, Paid, Note, Data) VALUES (?, ?, ?, ?, ?)"), V.L(V.S("Lunch"), V.F(12.5), V.B(true), V.Null, new BytesValue(new byte[] { 1, 2 })));
        ListValue rows = (ListValue)await Call(database, "Query", V.S("SELECT * FROM expense"));
        Assert.Single(rows.Items);
        MapValue row = (MapValue)rows.Items[0];
        V.Eq(V.I(1), row.Get("Id"));
        V.Eq(V.S("Lunch"), row.Get("Title"));
        V.Eq(V.F(12.5), row.Get("Amount"));
        V.Eq(V.I(1), row.Get("Paid"));
        V.Eq(V.Null, row.Get("Note"));
        Assert.Equal(new byte[] { 1, 2 }, ((BytesValue)row.Get("Data")).Data.ToArray());
        Assert.Equal(["Id", "Title", "Amount", "Paid", "Note", "Data"], row.Entries.Keys);
    }

    [Fact]
    public async Task ParametersBindByPositionAndByName()
    {
        ScriptValue database = await Memory();
        V.Eq(V.I(1), await Call(database, "Execute", V.S("INSERT INTO expense (Title, Amount) VALUES (@Title, @Amount)"), V.M(("Title", V.S("Bus")), ("Amount", V.I(3)))));
        V.Eq(V.I(1), await Call(database, "Execute", V.S("INSERT INTO expense (Title, Amount) VALUES (?, ?)"), V.L(V.S("Train"), V.I(9))));
        V.Eq(V.S("Train"), await Call(database, "Scalar", V.S("SELECT Title FROM expense WHERE Amount > ?"), V.L(V.I(5))));
        V.Eq(V.S("Bus"), await Call(database, "Scalar", V.S("SELECT Title FROM expense WHERE Title = @t"), V.M(("t", V.S("Bus")))));
        V.Eq(V.I(2), await Call(database, "Scalar", V.S("SELECT COUNT(*) FROM expense")));
        MapValue injection = (MapValue)await Call(database, "QueryOne", V.S("SELECT COUNT(*) AS Count FROM expense WHERE Title = ?"), V.L(V.S("x'; DROP TABLE expense; --")));
        V.Eq(V.I(0), injection.Get("Count"));
        V.Eq(V.I(2), await Call(database, "Scalar", V.S("SELECT COUNT(*) FROM expense")));
        await V.ThrowsTask("TypeError", async () => await Call(database, "Query", V.S("SELECT ?"), V.L(V.M())));
        await V.ThrowsTask("TypeError", async () => await Call(database, "Query", V.S("SELECT ?"), V.S("bad")));
    }

    [Fact]
    public async Task PlaceholdersInsideLiteralsCommentsAndIdentifiersAreLeftAlone()
    {
        ScriptValue database = await Memory();
        MapValue row = (MapValue)await Call(database, "QueryOne", V.S("SELECT '?' AS \"?\", ? AS [x?], /* ? */ ? AS two -- ?\n"), V.L(V.I(1), V.I(2)));
        V.Eq(V.S("?"), row.Get("?"));
        V.Eq(V.I(1), row.Get("x?"));
        V.Eq(V.I(2), row.Get("two"));
        V.Eq(V.I(5), await Call(database, "Scalar", V.S("SELECT ?2 + ?1"), V.L(V.I(2), V.I(3))));
    }

    [Fact]
    public async Task QueryOneScalarAndLastInsertedKey()
    {
        ScriptValue database = await Memory();
        V.Eq(V.Null, await Call(database, "QueryOne", V.S("SELECT * FROM expense")));
        V.Eq(V.Null, await Call(database, "Scalar", V.S("SELECT Title FROM expense")));
        await Call(database, "Execute", V.S("INSERT INTO expense (Title) VALUES ('a')"));
        await Call(database, "Execute", V.S("INSERT INTO expense (Title) VALUES ('b')"));
        V.Eq(V.I(2), await Call(database, "LastInsertedKey"));
        V.Eq(V.S("a"), ((MapValue)await Call(database, "QueryOne", V.S("SELECT Title FROM expense ORDER BY Id"))).Get("Title"));
        V.Eq(V.I(2), await Call(database, "Execute", V.S("UPDATE expense SET Paid = 1")));
    }

    [Fact]
    public async Task QueryIntoConvertsRowsToRecords()
    {
        ScriptValue database = await Memory();
        await Call(database, "Execute", V.S("INSERT INTO expense (Title, Amount, Paid) VALUES ('Lunch', 12.5, 1)"));
        RecordType record = new("Expense", [new RecordField { Name = "Title", Type = ScriptType.FromName("Text")! }, new RecordField { Name = "Amount", Type = ScriptType.FromName("Number")! }, new RecordField { Name = "Paid", Type = ScriptType.FromName("Condition")! }]);
        ListValue rows = (ListValue)await fixture.Method(context, database, "Query", fixture.Named([V.S("SELECT Title, Amount, Paid FROM expense")], ("into", record)));
        RecordValue expense = Assert.IsType<RecordValue>(rows.Items[0]);
        V.Eq(V.S("Lunch"), expense.Get("Title"));
        V.Eq(V.F(12.5), expense.Get("Amount"));
        V.Eq(V.B(true), expense.Get("Paid"));
    }

    [Fact]
    public async Task ErrorsAreDatabaseErrorsCarryingTheSql()
    {
        ScriptValue database = await Memory();
        ScriptException exception = await V.ThrowsTask("DatabaseError", async () => await Call(database, "Query", V.S("SELECT * FROM missing_table")));
        Assert.Contains("missing_table", exception.Message);
        V.Eq(V.S("SELECT * FROM missing_table"), ((MapValue)exception.Error.Data).Get("Sql"));
        await V.ThrowsTask("DatabaseError", async () => await Call(database, "Execute", V.S("INSERT INTO expense (Title) VALUES (NULL)")));
    }

    [Fact]
    public async Task TransactionsCommitOrRollBack()
    {
        ScriptValue database = await Memory();
        await Call(database, "Transaction", V.FnTask(async (_, _) =>
        {
            await Call(database, "Execute", V.S("INSERT INTO expense (Title) VALUES ('kept')"));
            return V.Null;
        }));
        V.Eq(V.I(1), await Call(database, "Scalar", V.S("SELECT COUNT(*) FROM expense")));
        ScriptException exception = await V.ThrowsTask("UserError", async () => await Call(database, "Transaction", V.FnTask(async (_, _) =>
        {
            await Call(database, "Execute", V.S("INSERT INTO expense (Title) VALUES ('lost')"));
            throw ScriptException.UserError("abort");
        })));
        Assert.Equal("abort", exception.Message);
        V.Eq(V.I(1), await Call(database, "Scalar", V.S("SELECT COUNT(*) FROM expense")));
        await Call(database, "Transaction", V.FnTask(async (_, _) =>
        {
            await Call(database, "Execute", V.S("INSERT INTO expense (Title) VALUES ('outer')"));
            await V.ThrowsTask("UserError", async () => await Call(database, "Transaction", V.FnTask(async (_, _) =>
            {
                await Call(database, "Execute", V.S("INSERT INTO expense (Title) VALUES ('inner')"));
                throw ScriptException.UserError("inner abort");
            })));
            return V.Null;
        }));
        V.Eq(V.S("kept,outer"), V.S(string.Join(',', ((ListValue)await Call(database, "Query", V.S("SELECT Title FROM expense ORDER BY Id"))).Items.Select(row => ((MapValue)row).Get("Title").ToText()))));
    }

    [Fact]
    public async Task AttachDetachAndExtensionLoadingAreRefused()
    {
        ScriptValue database = await Memory();
        string other = fixture.Folder.Combine("work", "other.db");
        await V.ThrowsTask("DatabaseError", async () => await Call(database, "Execute", V.S($"ATTACH DATABASE '{other}' AS other")));
        Assert.False(File.Exists(other));
        await V.ThrowsTask("DatabaseError", async () => await Call(database, "Execute", V.S("DETACH DATABASE other")));
        await V.ThrowsTask("DatabaseError", async () => await Call(database, "Query", V.S("SELECT load_extension('/lib/x86_64-linux-gnu/libm.so.6')")));
    }

    [Fact]
    public async Task VacuumIntoFollowsTheWriteFileRules()
    {
        ScriptValue database = await Open(fixture.Folder.Combine("work", "source.db"));
        await Call(database, "Execute", V.S("CREATE TABLE t (a INTEGER)"));
        string target = fixture.Folder.Combine("work", "backup.db");
        await Call(database, "Execute", V.S($"VACUUM INTO '{target}'"));
        Assert.True(File.Exists(target));
        await V.ThrowsTask("DatabaseError", async () => await Call(database, "Execute", V.S("VACUUM INTO ?"), V.Strings("x.db")));
        IInstanceContext limited = fixture.Context(new PermissionGrant { Permissions = new HashSet<string> { "ReadFiles", "WriteFiles" } }, "limited");
        ScriptValue guarded = await fixture.Call(limited, "Database", "Open", V.S(fixture.Folder.Combine("work", "guarded.db")));
        string bashrc = Path.Combine(fixture.Home, ".bashrc");
        await V.ThrowsTask("PermissionError", async () => await fixture.Method(limited, guarded, "Execute", V.S($"VACUUM INTO '{bashrc}'")));
        Assert.False(File.Exists(bashrc));
    }

    [Fact]
    public async Task ClosedDatabasesRefuseFurtherUse()
    {
        ScriptValue database = await Memory();
        await Call(database, "Close");
        await Call(database, "Close");
        ScriptException exception = await V.ThrowsTask("DatabaseError", async () => await Call(database, "Query", V.S("SELECT 1")));
        Assert.Contains("closed", exception.Message);
    }

    [Fact]
    public async Task DatabasesAreClosedWhenTheInstanceStops()
    {
        string path = fixture.Folder.Combine("work", "stop.db");
        DatabaseValue database = (DatabaseValue)await Open(path);
        await context.Stop();
        Assert.True(database.Connection.IsClosed);
    }

    [Fact]
    public async Task OpeningNeedsReadAndWritePermissionsAndProtectedPathsNeedShell()
    {
        IInstanceContext readOnly = fixture.Context(new PermissionGrant { Permissions = new HashSet<string> { "ReadFiles" } }, "readonly");
        ScriptException exception = await V.ThrowsTask("PermissionError", async () => await fixture.Call(readOnly, "Database", "Open", V.S(fixture.Folder.Combine("work", "no.db"))));
        Assert.Contains("WriteFiles", exception.Message);
        Assert.False(File.Exists(fixture.Folder.Combine("work", "no.db")));
        IInstanceContext files = fixture.Context(new PermissionGrant { Permissions = new HashSet<string> { "ReadFiles", "WriteFiles" } }, "files");
        ScriptException protectedPath = await V.ThrowsTask("PermissionError", async () => await fixture.Call(files, "Database", "Open", V.S(Path.Combine(fixture.Home, ".config", "ctrl", "x.db"))));
        Assert.Contains("Shell", protectedPath.Message);
    }

    [Fact]
    public async Task RawMarksDynamicText()
        => V.Eq(V.S("SELECT 1"), await fixture.Call(context, "Database", "Raw", V.S("SELECT 1")));
}
