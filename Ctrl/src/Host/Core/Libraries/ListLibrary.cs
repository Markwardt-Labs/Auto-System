namespace Markwardt.ControlScript;

/// <summary>
/// The methods and properties of <c>List</c>. Callbacks receive <c>(item, index)</c> and may suspend.
/// </summary>
/// <param name="operations">The value operations.</param>
internal sealed class ListLibrary(IValueOperations operations) : IBuiltinLibrary
{
    private readonly string type = "List";

    private int Count(BoundArguments arguments)
    {
        long count = arguments.Integer(0);
        return count < 0 ? throw ScriptException.ValueError("The count cannot be negative") : (int)Math.Min(count, int.MaxValue);
    }

    private ValueTask<ScriptValue> Call(IScriptCallable callable, ScriptValue item, int index, CancellationToken cancellation = default)
        => callable.Invoke(CallArguments.Callback(item, new IntegerValue(index)), cancellation);

    private ValueTask<Slot> CallSlot(IScriptCallable callable, Slot item, int index, CancellationToken cancellation = default)
        => callable.InvokeCallback(item, Slot.FromInteger(index), 2, cancellation);

    private bool IsTrue(Slot value)
        => value.IsCondition ? value.Condition : operations.IsTrue(value.Value!);

    private List<(ScriptValue Item, int Index)> Snapshot(BoundArguments arguments)
        => [.. arguments.Self<ListValue>().Items.Select((item, index) => (item, index))];

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.Property(type, "Length", "The number of items.", value => ((ListValue)value).Count);
        registry.MethodSlot(type, "Add(...items)", "Appends items.", arguments =>
        {
            arguments.Self<ListValue>().AddRange(arguments.As<ListValue>(0).Items);
            return NullValue.Instance;
        });
        registry.MethodSlot(type, "RemoveLast()", "Removes and returns the last item, or null when empty.", arguments =>
        {
            ListValue list = arguments.Self<ListValue>();
            return list.Count == 0 ? NullValue.Instance : list.RemoveAt(list.Count - 1);
        });
        registry.MethodSlot(type, "Insert(index, item)", "Inserts at an index.", arguments =>
        {
            ListValue list = arguments.Self<ListValue>();
            long index = arguments.Integer(0);
            if (index < 0 || index > list.Count)
            {
                throw ScriptException.IndexError($"Index {index} is out of range for a List of length {list.Count}");
            }

            list.Insert((int)index, arguments[1]);
            return NullValue.Instance;
        });
        registry.MethodSlot(type, "RemoveAt(index)", "Removes and returns the item at an index.", arguments =>
        {
            ListValue list = arguments.Self<ListValue>();
            long index = arguments.Integer(0);
            long position = index < 0 ? index + list.Count : index;
            return position >= 0 && position < list.Count ? list.RemoveAt((int)position) : throw ScriptException.IndexError($"Index {index} is out of range for a List of length {list.Count}");
        });
        registry.MethodSlot(type, "Remove(item)", "Removes the first equal item and returns whether it found one.", arguments =>
        {
            ListValue list = arguments.Self<ListValue>();
            int index = list.Items.IndexOf(arguments.GetSlot(0));
            if (index >= 0)
            {
                list.RemoveAt(index);
            }

            return index >= 0;
        });
        registry.MethodSlot(type, "Clear()", "Empties the list.", arguments =>
        {
            arguments.Self<ListValue>().Clear();
            return NullValue.Instance;
        });
        registry.MethodSlot(type, "AddRange(other)", "Appends the items of another list.", arguments =>
        {
            arguments.Self<ListValue>().AddRange(operations.Iterate(arguments[0]).ToList());
            return NullValue.Instance;
        });
        registry.MethodTaskSlot(type, "Sort(keySelector = null)", "Sorts in place, stably.", async (arguments, cancellation) =>
        {
            ListValue list = arguments.Self<ListValue>();
            list.Replace(await Sort(list, arguments.OptionalCallable(0), cancellation));
            return NullValue.Instance;
        });
        registry.MethodSlot(type, "Reverse()", "Reverses in place.", arguments =>
        {
            ListValue list = arguments.Self<ListValue>();
            list.Replace(list.Items.AsEnumerable().Reverse().ToList());
            return NullValue.Instance;
        });
        registry.MethodTaskSlot(type, "Sorted(keySelector = null)", "A new sorted list; stable, so items with equal keys keep their order.", async (arguments, cancellation) => ListValue.Of(await Sort(arguments.Self<ListValue>(), arguments.OptionalCallable(0), cancellation)));
        registry.MethodSlot(type, "Reversed()", "A new reversed list.", arguments => ListValue.Of(arguments.Self<ListValue>().Items.AsEnumerable().Reverse()));
        registry.MethodSlot(type, "IndexOf(item)", "The index of the first equal item, or -1.", arguments => arguments.Self<ListValue>().Items.IndexOf(arguments.GetSlot(0)));
        registry.MethodSlot(type, "Contains(item)", "Whether an equal item is present.", arguments => arguments.Self<ListValue>().Items.IndexOf(arguments.GetSlot(0)) >= 0);
        registry.MethodSlot(type, "Slice(start, end = null)", "A new list; the same as indexing with a range.", arguments => operations.Index(arguments.Receiver, new RangeValue(arguments.Integer(0), arguments.OptionalInteger(1), false)));
        registry.MethodTaskSlot(type, "Select(transform)", "Transforms every item.", async (arguments, cancellation) =>
        {
            Slot[] items = arguments.Self<ListValue>().Items.ToSlots();
            ListValue result = new();
            for (int index = 0; index < items.Length; index++)
            {
                result.Items.AddSlot(await CallSlot(arguments.Callable(0), items[index], index, cancellation));
            }

            return result;
        });
        registry.MethodTaskSlot(type, "Where(predicate)", "Keeps the items the predicate accepts.", async (arguments, cancellation) =>
        {
            Slot[] items = arguments.Self<ListValue>().Items.ToSlots();
            ListValue result = new();
            for (int index = 0; index < items.Length; index++)
            {
                if (IsTrue(await CallSlot(arguments.Callable(0), items[index], index, cancellation)))
                {
                    result.Items.AddSlot(items[index]);
                }
            }

            return result;
        });
        registry.MethodTaskSlot(type, "SelectMany(transform)", "Transforms every item to a list and concatenates the lists.", async (arguments, cancellation) =>
        {
            List<ScriptValue> result = [];
            foreach ((ScriptValue item, int index) in Snapshot(arguments))
            {
                ScriptValue mapped = await Call(arguments.Callable(0), item, index, cancellation);
                result.AddRange(mapped is ListValue list ? list.Items : throw ScriptException.TypeError($"SelectMany needs the function to return a List but it returned {mapped.TypeName}"));
            }

            return ListValue.Of(result);
        });
        registry.MethodTaskSlot(type, "Aggregate(combine, initial)", "Folds with combine(accumulated, item).", async (arguments, cancellation) =>
        {
            Slot accumulated = Slot.From(arguments[1]);
            foreach (Slot item in arguments.Self<ListValue>().Items.ToSlots())
            {
                accumulated = await arguments.Callable(0).InvokeCallback(accumulated, item, 2, cancellation);
            }

            return accumulated.Value!;
        });
        registry.MethodTaskSlot(type, "Find(predicate)", "The first matching item, or null.", async (arguments, cancellation) =>
        {
            int index = await FindIndex(arguments, cancellation);
            return index < 0 ? NullValue.Instance : arguments.Self<ListValue>()[index];
        });
        registry.MethodTaskSlot(type, "FindIndex(predicate)", "The index of the first matching item, or -1.", async (arguments, cancellation) => await FindIndex(arguments, cancellation));
        registry.MethodTaskSlot(type, "Any(predicate)", "Whether any item matches.", async (arguments, cancellation) => await FindIndex(arguments, cancellation) >= 0);
        registry.MethodTaskSlot(type, "All(predicate)", "Whether every item matches.", async (arguments, cancellation) =>
        {
            Slot[] items = arguments.Self<ListValue>().Items.ToSlots();
            for (int index = 0; index < items.Length; index++)
            {
                if (!IsTrue(await CallSlot(arguments.Callable(0), items[index], index, cancellation)))
                {
                    return false;
                }
            }

            return true;
        });
        registry.MethodTaskSlot(type, "ForEach(action)", "Calls action(item, index) for effect.", async (arguments, cancellation) =>
        {
            Slot[] items = arguments.Self<ListValue>().Items.ToSlots();
            for (int index = 0; index < items.Length; index++)
            {
                await CallSlot(arguments.Callable(0), items[index], index, cancellation);
            }

            return NullValue.Instance;
        });
        registry.MethodSlot(type, "Join(separator = \"\")", "Joins the items converted with ToString.", arguments => string.Join(arguments.Text(0), arguments.Self<ListValue>().Items.Select(item => item.ToText())));
        registry.MethodSlot(type, "First()", "The first item, or null when empty.", arguments => arguments.Self<ListValue>().Items.FirstOrDefault() ?? NullValue.Instance);
        registry.MethodSlot(type, "Last()", "The last item, or null when empty.", arguments => arguments.Self<ListValue>().Items.LastOrDefault() ?? NullValue.Instance);
        registry.MethodTaskSlot(type, "MaximumBy(keySelector)", "The item with the largest key, or null when empty; the first wins a tie.", (arguments, cancellation) => Extreme(arguments, 1, cancellation));
        registry.MethodTaskSlot(type, "MinimumBy(keySelector)", "The item with the smallest key, or null when empty; the first wins a tie.", (arguments, cancellation) => Extreme(arguments, -1, cancellation));
        registry.MethodTaskSlot(type, "Sum(selector = null)", "The sum of numbers or durations (of the selector's results); 0 when empty.", Sum);
        registry.MethodSlot(type, "Minimum()", "The smallest item, or null when empty.", arguments => Pick(arguments.Self<ListValue>().Items, -1));
        registry.MethodSlot(type, "Maximum()", "The largest item, or null when empty.", arguments => Pick(arguments.Self<ListValue>().Items, 1));
        registry.MethodSlot(type, "Distinct()", "Removes duplicates, keeping first occurrences.", arguments => ListValue.Of(SetValue.Of(arguments.Self<ListValue>().Items).Items));
        registry.MethodSlot(type, "ToSet()", "A Set of the distinct items.", arguments => SetValue.Of(arguments.Self<ListValue>().Items));
        registry.MethodTaskSlot(type, "GroupBy(keySelector)", "Map from ToString(keySelector(item)) to a list of items.", async (arguments, cancellation) =>
        {
            MapValue groups = new();
            foreach ((ScriptValue item, int index) in Snapshot(arguments))
            {
                string key = (await Call(arguments.Callable(0), item, index, cancellation)).ToText();
                if (!groups.Entries.TryGetValue(key, out ScriptValue? group))
                {
                    group = new ListValue();
                    groups.Entries[key] = group;
                }

                ((ListValue)group).Items.Add(item);
            }

            return groups;
        });
        registry.MethodSlot(type, "Zip(other)", "List of [first, second] pairs, as long as the shorter list.", arguments => ListValue.Of(arguments.Self<ListValue>().Items.Zip(arguments.As<ListValue>(0).Items, (first, second) => (ScriptValue)ListValue.Of([first, second]))));
        registry.MethodSlot(type, "Take(count)", "The first count items.", arguments => ListValue.Of(arguments.Self<ListValue>().Items.Take(Count(arguments))));
        registry.MethodSlot(type, "Skip(count)", "All but the first count items.", arguments => ListValue.Of(arguments.Self<ListValue>().Items.Skip(Count(arguments))));
        registry.MethodSlot(type, "TakeLast(count)", "The last count items.", arguments => ListValue.Of(arguments.Self<ListValue>().Items.TakeLast(Count(arguments))));
        registry.MethodSlot(type, "SkipLast(count)", "All but the last count items.", arguments => ListValue.Of(arguments.Self<ListValue>().Items.SkipLast(Count(arguments))));
        registry.MethodSlot(type, "Chunk(size)", "Splits into lists of at most size items.", arguments =>
        {
            int size = Count(arguments);
            return size == 0 ? throw ScriptException.ValueError("A chunk size must be at least 1") : ListValue.Of(arguments.Self<ListValue>().Items.Chunk(size).Select(chunk => (ScriptValue)ListValue.Of(chunk)));
        });
        registry.MethodSlot(type, "Flatten()", "Expands the items that are lists by one level.", arguments => ListValue.Of(arguments.Self<ListValue>().Items.SelectMany(item => item is ListValue inner ? inner.Items : [item])));
        registry.MethodSlot(type, "Clone(deep = false)", "A copy; deep also copies nested lists, maps, sets and records.", arguments => Cloner.Clone(arguments.Receiver, arguments.Condition(0)));
        registry.TransientMethods(type, ["RemoveLast", "Insert", "RemoveAt", "Remove", "IndexOf", "Contains", "Join", "First", "Last", "Minimum", "Maximum", "Take", "Skip", "TakeLast", "SkipLast"]);
    }

    private async ValueTask<List<ScriptValue>> Sort(ListValue list, IScriptCallable? keySelector, CancellationToken cancellation = default)
    {
        List<ScriptValue> items = [.. list.Items];
        List<(ScriptValue Item, ScriptValue Key)> keyed = [];
        for (int index = 0; index < items.Count; index++)
        {
            keyed.Add((items[index], keySelector is null ? items[index] : await Call(keySelector, items[index], index, cancellation)));
        }

        try
        {
            return [.. keyed.OrderBy(pair => pair.Key, Comparer<ScriptValue>.Create(operations.CompareForSort)).Select(pair => pair.Item)];
        }
        catch (InvalidOperationException exception) when (exception.InnerException is ScriptException inner)
        {
            throw inner;
        }
    }

    private async ValueTask<int> FindIndex(BoundArguments arguments, CancellationToken cancellation = default)
    {
        Slot[] items = arguments.Self<ListValue>().Items.ToSlots();
        for (int index = 0; index < items.Length; index++)
        {
            if (IsTrue(await CallSlot(arguments.Callable(0), items[index], index, cancellation)))
            {
                return index;
            }
        }

        return -1;
    }

    private async ValueTask<Slot> Extreme(BoundArguments arguments, int direction, CancellationToken cancellation = default)
    {
        ScriptValue? best = null;
        ScriptValue? bestKey = null;
        foreach ((ScriptValue item, int index) in Snapshot(arguments))
        {
            ScriptValue key = await Call(arguments.Callable(0), item, index, cancellation);
            if (best is null || Math.Sign(operations.CompareForSort(key, bestKey!)) == direction)
            {
                best = item;
                bestKey = key;
            }
        }

        return best ?? NullValue.Instance;
    }

    private async ValueTask<Slot> Sum(BoundArguments arguments, CancellationToken cancellation = default)
    {
        Slot[] items = arguments.Self<ListValue>().Items.ToSlots();
        Slot[] values = new Slot[items.Length];
        for (int index = 0; index < items.Length; index++)
        {
            values[index] = arguments.IsNull(0) ? items[index] : await CallSlot(arguments.Callable(0), items[index], index, cancellation);
        }

        if (values.Length == 0)
        {
            return 0;
        }

        foreach (Slot value in values)
        {
            if (!value.IsInteger && !value.IsNumber && value.Reference is not (DurationValue or PercentValue))
            {
                throw ScriptException.TypeError($"Sum needs numbers or durations but found {(value.Value ?? NullValue.Instance).TypeName}");
            }
        }

        Slot total = values[0];
        foreach (Slot value in values.Skip(1))
        {
            if (total.IsInteger && value.IsInteger)
            {
                try
                {
                    total = checked(total.Integer + value.Integer);
                }
                catch (OverflowException)
                {
                    throw ScriptException.ArithmeticError("Integer overflow");
                }
            }
            else if ((total.IsInteger || total.IsNumber) && (value.IsInteger || value.IsNumber))
            {
                total = (total.IsInteger ? total.Integer : total.Number) + (value.IsInteger ? value.Integer : value.Number);
            }
            else
            {
                total = operations.Add(total.Value!, value.Value!);
            }
        }

        return total.Value!;
    }

    private ScriptValue Pick(IReadOnlyList<ScriptValue> items, int direction)
    {
        ScriptValue? best = null;
        foreach (ScriptValue item in items)
        {
            if (best is null || Math.Sign(operations.CompareForSort(item, best)) == direction)
            {
                best = item;
            }
        }

        return best ?? NullValue.Instance;
    }
}
