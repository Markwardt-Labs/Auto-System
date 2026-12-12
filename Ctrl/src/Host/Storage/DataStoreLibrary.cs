namespace Markwardt.ControlScript;

/// <summary>
/// The <c>DataStore</c> namespace and the <c>StoreCollection</c> handle: permission checks and value conversion around <see cref="IStoreAccess"/>.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="access">The store access.</param>
/// <param name="keys">The key rules.</param>
internal sealed class DataStoreLibrary(IInstanceContextAccessor accessor, IStoreAccess access, IStoreKeys keys) : IBuiltinLibrary
{
    private IPermissionGate Gate => accessor.Current.Permissions;

    private string Writer => accessor.Current.Name;

    private async ValueTask<ScriptValue> Read(string key, ScriptValue fallback, CancellationToken cancellation = default)
    {
        Gate.RequireStoreKey(key, false);
        return await access.Get(key, cancellation) ?? fallback;
    }

    private async ValueTask<IReadOnlyList<string>> KeysOf(string prefix, CancellationToken cancellation = default)
    {
        Gate.RequireStorePrefix(prefix, false);
        IPermissionGate gate = Gate;
        return [.. (await access.Keys(prefix, cancellation)).Where(gate.IsStoreKeyInScope)];
    }

    private ScriptValue Watch(string prefix)
    {
        IInstanceContext context = accessor.Current;
        context.Permissions.RequireStorePrefix(prefix, false);
        IStoreListener listener = access.Listen(prefix, context.Permissions.IsStoreKeyInScope);
        EnumerationType kinds = HostRecords.StoreChangeKind;
        StreamHandle stream = new(async cancellation =>
        {
            StoreChangeEvent? change = await listener.Next(cancellation);
            return change is null
                ? null
                : HostRecords.StoreChange.Create([change.Key, kinds.Member(change.Kind), change.Json is null ? NullValue.Instance : access.Parse(change.Json), change.Writer], []);
        }, () =>
        {
            listener.Dispose();
            return ValueTask.CompletedTask;
        });
        return stream;
    }

    private ScriptValue Pair(string key, ScriptValue value)
        => ListValue.Of([key, value]);

    private string NewMember(StoreCollectionValue collection)
        => collection.Prefix + Guid.NewGuid().ToString();

    private void Validate(StoreCollectionValue collection, string key)
    {
        string full = collection.FullKey(key);
        keys.ValidateKey(full);
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "DataStore";
        registry.Register(HostRecords.StoreChangeKind);
        registry.Register(HostRecords.StoreChange);
        registry.FunctionTaskSlot(owner, "Get(key, default = null)", "The stored value, or the default.", async (arguments, cancellation) => await Read(arguments.Text(0), arguments[1], cancellation), true, "ReadStore");
        registry.FunctionTaskSlot(owner, "Set(key, value)", "Stores a value; the last writer wins.", async (arguments, cancellation) =>
        {
            Gate.RequireStoreKey(arguments.Text(0), true);
            await access.Set(arguments.Text(0), arguments[1], Writer, cancellation);
            return NullValue.Instance;
        }, true, "WriteStore");
        registry.FunctionTaskSlot(owner, "Remove(key)", "Deletes a key and returns whether it existed.", async (arguments, cancellation) =>
        {
            Gate.RequireStoreKey(arguments.Text(0), true);
            return await access.Remove(arguments.Text(0), Writer, cancellation);
        }, true, "WriteStore");
        registry.FunctionTaskSlot(owner, "Exists(key)", "Whether the key has a value.", async (arguments, cancellation) =>
        {
            Gate.RequireStoreKey(arguments.Text(0), false);
            return await access.Exists(arguments.Text(0), cancellation);
        }, true, "ReadStore");
        registry.FunctionTaskSlot(owner, "Keys(prefix = \"\")", "The keys that start with the prefix, sorted.", async (arguments, cancellation) =>
            ListValue.Of((await KeysOf(arguments.Text(0), cancellation)).Select(key => (ScriptValue)key)), true, "ReadStore");
        registry.FunctionTaskSlot(owner, "Update(key, transform, default = null)", "Atomically replaces a value with transform(current), retrying when another script wrote the key in between; returns the new value.", async (arguments, cancellation) =>
        {
            Gate.RequireStoreKey(arguments.Text(0), true);
            IScriptCallable transform = arguments.Callable(1);
            return await access.Update(arguments.Text(0), async current => await transform.Invoke(CallArguments.Of(current), cancellation), arguments[2], Writer, cancellation);
        }, true, "WriteStore");
        registry.FunctionTaskSlot(owner, "Transaction(action)", "Runs the function with its store reads and writes applied together or not at all.", async (arguments, cancellation) =>
        {
            Gate.Require("WriteStore", "Running a data store transaction");
            IScriptCallable action = arguments.Callable(0);
            return await access.Transaction(async () => await action.Invoke(CallArguments.Empty, cancellation), Writer, cancellation);
        }, true, "WriteStore");
        registry.FunctionSlot(owner, "Watch(prefix = \"\")", "A Stream of StoreChange records for the keys under the prefix.", arguments => Watch(arguments.Text(0)), "ReadStore");
        registry.FunctionSlot(owner, "Collection(name)", "A StoreCollection for values kept under name/.", arguments =>
        {
            keys.ValidateKey(arguments.Text(0));
            return new StoreCollectionValue(arguments.Text(0));
        });

        string type = "StoreCollection";
        registry.MethodTaskSlot(type, "Add(value)", "Stores a value under a new generated key and returns the key.", async (arguments, cancellation) =>
        {
            StoreCollectionValue collection = arguments.Self<StoreCollectionValue>();
            string full = NewMember(collection);
            Gate.RequireStoreKey(full, true);
            await access.Set(full, arguments[0], Writer, cancellation);
            return collection.MemberKey(full);
        });
        registry.MethodTaskSlot(type, "Get(key)", "The value under the key, or null.", async (arguments, cancellation) =>
        {
            StoreCollectionValue collection = arguments.Self<StoreCollectionValue>();
            Validate(collection, arguments.Text(0));
            return await Read(collection.FullKey(arguments.Text(0)), NullValue.Instance, cancellation);
        });
        registry.MethodTaskSlot(type, "Set(key, value)", "Stores a value under the key.", async (arguments, cancellation) =>
        {
            StoreCollectionValue collection = arguments.Self<StoreCollectionValue>();
            Validate(collection, arguments.Text(0));
            string full = collection.FullKey(arguments.Text(0));
            Gate.RequireStoreKey(full, true);
            await access.Set(full, arguments[1], Writer, cancellation);
            return NullValue.Instance;
        });
        registry.MethodTaskSlot(type, "Remove(key)", "Removes the key and returns whether it existed.", async (arguments, cancellation) =>
        {
            StoreCollectionValue collection = arguments.Self<StoreCollectionValue>();
            Validate(collection, arguments.Text(0));
            string full = collection.FullKey(arguments.Text(0));
            Gate.RequireStoreKey(full, true);
            return await access.Remove(full, Writer, cancellation);
        });
        registry.MethodTaskSlot(type, "All()", "A list of [key, value] pairs in the order added.", async (arguments, cancellation) =>
        {
            StoreCollectionValue collection = arguments.Self<StoreCollectionValue>();
            Gate.RequireStorePrefix(collection.Prefix, false);
            IPermissionGate gate = Gate;
            return ListValue.Of((await access.Entries(collection.Prefix, true, cancellation)).Where(entry => gate.IsStoreKeyInScope(entry.Key)).Select(entry => Pair(collection.MemberKey(entry.Key), entry.Value)));
        });
        registry.MethodTaskSlot(type, "Find(predicate)", "The first [key, value] pair whose value matches, or null.", async (arguments, cancellation) =>
        {
            StoreCollectionValue collection = arguments.Self<StoreCollectionValue>();
            Gate.RequireStorePrefix(collection.Prefix, false);
            IScriptCallable predicate = arguments.Callable(0);
            IPermissionGate gate = Gate;
            foreach (KeyValuePair<string, ScriptValue> entry in await access.Entries(collection.Prefix, true, cancellation))
            {
                if (gate.IsStoreKeyInScope(entry.Key) && await predicate.InvokeCallback([entry.Value, collection.MemberKey(entry.Key)], cancellation) is ConditionValue { Value: true })
                {
                    return Pair(collection.MemberKey(entry.Key), entry.Value);
                }
            }

            return NullValue.Instance;
        });
        registry.MethodTaskSlot(type, "Count()", "The number of values in the collection.", async (arguments, cancellation) =>
        {
            StoreCollectionValue collection = arguments.Self<StoreCollectionValue>();
            return (await KeysOf(collection.Prefix, cancellation)).Count;
        });
        registry.MethodSlot(type, "Watch()", "A Stream of StoreChange records for the collection.", arguments => Watch(arguments.Self<StoreCollectionValue>().Prefix));
    }
}
