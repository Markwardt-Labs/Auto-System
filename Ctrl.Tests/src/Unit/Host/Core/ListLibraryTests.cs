namespace Markwardt.ControlScript.Tests;

public sealed class ListLibraryTests
{
    private readonly CoreFixture fixture = new();

    [Fact]
    public async Task LengthAndMutationMethodsChangeTheListInPlace()
    {
        ListValue list = V.Ints(1);
        int changes = 0;
        list.Changed += _ => changes++;
        await fixture.Method(list, "Add", V.I(2), V.I(3));
        V.Eq(V.Ints(1, 2, 3), list);
        V.Eq(V.I(3), fixture.Property(list, "Length"));
        V.Eq(V.I(3), await fixture.Method(list, "RemoveLast"));
        await fixture.Method(list, "Insert", V.I(1), V.I(9));
        V.Eq(V.Ints(1, 9, 2), list);
        V.Eq(V.I(9), await fixture.Method(list, "RemoveAt", V.I(1)));
        V.Eq(V.I(2), await fixture.Method(list, "RemoveAt", V.I(-1)));
        await fixture.Method(list, "AddRange", V.Ints(7, 8));
        V.Eq(V.Ints(1, 7, 8), list);
        await fixture.Method(list, "Clear");
        V.Eq(V.Ints(), list);
        Assert.Equal(7, changes);
    }

    [Fact]
    public async Task RemoveLastOfAnEmptyListIsNull()
    {
        V.Eq(V.Null, await fixture.Method(V.Ints(), "RemoveLast"));
        V.Eq(V.Null, await fixture.Method(V.Ints(), "First"));
        V.Eq(V.Null, await fixture.Method(V.Ints(), "Last"));
    }

    [Fact]
    public async Task InsertAndRemoveAtCheckTheirIndexes()
    {
        await V.ThrowsTask("IndexError", async () => await fixture.Method(V.Ints(1), "Insert", V.I(5), V.I(0)));
        await V.ThrowsTask("IndexError", async () => await fixture.Method(V.Ints(1), "RemoveAt", V.I(1)));
        ListValue list = V.Ints(1);
        await fixture.Method(list, "Insert", V.I(1), V.I(2));
        V.Eq(V.Ints(1, 2), list);
    }

    [Fact]
    public async Task RemoveUsesLanguageEquality()
    {
        ListValue list = V.L(V.I(1), V.S("1"), V.F(2));
        V.Eq(V.B(false), await fixture.Method(list, "Remove", V.I(3)));
        V.Eq(V.B(true), await fixture.Method(list, "Remove", V.I(2)));
        V.Eq(V.L(V.I(1), V.S("1")), list);
        V.Eq(V.I(1), await fixture.Method(list, "IndexOf", V.S("1")));
        V.Eq(V.I(-1), await fixture.Method(list, "IndexOf", V.S("x")));
        V.Eq(V.B(true), await fixture.Method(list, "Contains", V.F(1)));
        V.Eq(V.B(false), await fixture.Method(list, "Contains", V.S("2")));
    }

    [Fact]
    public async Task SortedIsStableAndSortInPlaceWorks()
    {
        ListValue people = V.L(V.M(("n", V.S("b")), ("age", V.I(30))), V.M(("n", V.S("a")), ("age", V.I(25))), V.M(("n", V.S("c")), ("age", V.I(30))), V.M(("n", V.S("d")), ("age", V.I(25))));
        FunctionValue byAge = V.Fn(items => ((MapValue)items[0]).Get("age"));
        ListValue sorted = (ListValue)await fixture.Method(people, "Sorted", byAge);
        Assert.Equal(["a", "d", "b", "c"], sorted.Items.Select(item => ((StringValue)((MapValue)item).Get("n")).Text));
        Assert.Equal(["b", "a", "c", "d"], people.Items.Select(item => ((StringValue)((MapValue)item).Get("n")).Text));
        await fixture.Method(people, "Sort", byAge);
        Assert.Equal(["a", "d", "b", "c"], people.Items.Select(item => ((StringValue)((MapValue)item).Get("n")).Text));
    }

    [Fact]
    public async Task SortedWithoutASelectorOrdersByValue()
    {
        V.Eq(V.Ints(1, 2, 3), await fixture.Method(V.Ints(3, 1, 2), "Sorted"));
        V.Eq(V.Strings("a", "b"), await fixture.Method(V.Strings("b", "a"), "Sorted"));
        V.Eq(V.L(V.F(0.5), V.I(1), V.F(2)), await fixture.Method(V.L(V.F(2), V.F(0.5), V.I(1)), "Sorted"));
        await V.ThrowsTask("TypeError", async () => await fixture.Method(V.L(V.I(1), V.S("a")), "Sorted"));
    }

    [Fact]
    public async Task ReverseAndReversed()
    {
        ListValue list = V.Ints(1, 2, 3);
        V.Eq(V.Ints(3, 2, 1), await fixture.Method(list, "Reversed"));
        V.Eq(V.Ints(1, 2, 3), list);
        await fixture.Method(list, "Reverse");
        V.Eq(V.Ints(3, 2, 1), list);
    }

    [Fact]
    public async Task SliceMatchesIndexingWithARange()
    {
        V.Eq(V.Ints(1, 2), await fixture.Method(V.Ints(0, 1, 2, 3), "Slice", V.I(1), V.I(3)));
        V.Eq(V.Ints(2, 3), await fixture.Method(V.Ints(0, 1, 2, 3), "Slice", V.I(2)));
        V.Eq(V.Ints(2, 3), await fixture.Method(V.Ints(0, 1, 2, 3), "Slice", V.I(-2)));
    }

    [Fact]
    public async Task SelectWhereAndSelectManyPassItemAndIndex()
    {
        List<long> indexes = [];
        FunctionValue withIndex = V.Fn(items =>
        {
            indexes.Add(((IntegerValue)items[1]).Value);
            return V.I(((IntegerValue)items[0]).Value * 10);
        });
        V.Eq(V.Ints(10, 20, 30), await fixture.Method(V.Ints(1, 2, 3), "Select", withIndex));
        Assert.Equal([0L, 1L, 2L], indexes);
        V.Eq(V.Ints(2, 4), await fixture.Method(V.Ints(1, 2, 3, 4), "Where", V.Fn(items => V.B(((IntegerValue)items[0]).Value % 2 == 0))));
        V.Eq(V.Ints(1, 3), await fixture.Method(V.Ints(1, 2, 3, 4), "Where", V.Fn(items => V.B(((IntegerValue)items[1]).Value % 2 == 0))));
        V.Eq(V.Ints(1, 1, 2, 2), await fixture.Method(V.Ints(1, 2), "SelectMany", V.Fn(items => V.L(items[0], items[0]))));
        await V.ThrowsTask("TypeError", async () => await fixture.Method(V.Ints(1), "SelectMany", V.Fn(items => items[0])));
        await V.ThrowsTask("TypeError", async () => await fixture.Method(V.Ints(1), "Where", V.Fn(items => items[0])));
    }

    [Fact]
    public async Task CallbacksMayDeclareFewerParametersAndMayBeBuiltIns()
    {
        FunctionValue toText = new(fixture.Registry.FindFunction(string.Empty, "ToString")!.ToCallable());
        V.Eq(V.Strings("1", "2"), await fixture.Method(V.Ints(1, 2), "Select", toText));
    }

    [Fact]
    public async Task CallbacksAreAwaitedWhenTheySuspend()
    {
        FunctionValue slow = V.FnTask(async (items, _) =>
        {
            await Task.Yield();
            return V.I(((IntegerValue)items[0]).Value + 1);
        });
        V.Eq(V.Ints(2, 3), await fixture.Method(V.Ints(1, 2), "Select", slow));
    }

    [Fact]
    public async Task AggregateFoldsWithAnInitialValue()
    {
        FunctionValue add = V.Fn(items => fixture.Operations.Add(items[0], items[1]));
        V.Eq(V.I(16), await fixture.Method(V.Ints(1, 2, 3), "Aggregate", add, V.I(10)));
        V.Eq(V.I(10), await fixture.Method(V.Ints(), "Aggregate", add, V.I(10)));
        V.Eq(V.S("abc"), await fixture.Method(V.Strings("b", "c"), "Aggregate", add, V.S("a")));
    }

    [Fact]
    public async Task FindAnyAllAndForEach()
    {
        FunctionValue big = V.Fn(items => V.B(((IntegerValue)items[0]).Value > 2));
        V.Eq(V.I(3), await fixture.Method(V.Ints(1, 3, 5), "Find", big));
        V.Eq(V.Null, await fixture.Method(V.Ints(1), "Find", big));
        V.Eq(V.I(1), await fixture.Method(V.Ints(1, 3, 5), "FindIndex", big));
        V.Eq(V.I(-1), await fixture.Method(V.Ints(1), "FindIndex", big));
        V.Eq(V.B(true), await fixture.Method(V.Ints(1, 3), "Any", big));
        V.Eq(V.B(false), await fixture.Method(V.Ints(), "Any", big));
        V.Eq(V.B(true), await fixture.Method(V.Ints(), "All", big));
        V.Eq(V.B(false), await fixture.Method(V.Ints(3, 1), "All", big));
        List<string> seen = [];
        await fixture.Method(V.Strings("a", "b"), "ForEach", V.Fn(items =>
        {
            seen.Add($"{items[0].ToText()}{items[1].ToText()}");
            return V.Null;
        }));
        Assert.Equal(["a0", "b1"], seen);
    }

    [Fact]
    public async Task JoinConvertsWithToString()
    {
        V.Eq(V.S("1, a, null, 2.0"), await fixture.Method(V.L(V.I(1), V.S("a"), V.Null, V.F(2)), "Join", V.S(", ")));
        V.Eq(V.S("123"), await fixture.Method(V.Ints(1, 2, 3), "Join"));
        V.Eq(V.S(string.Empty), await fixture.Method(V.Ints(), "Join"));
    }

    [Fact]
    public async Task FirstAndLast()
    {
        V.Eq(V.I(1), await fixture.Method(V.Ints(1, 2), "First"));
        V.Eq(V.I(2), await fixture.Method(V.Ints(1, 2), "Last"));
    }

    [Fact]
    public async Task MaximumByAndMinimumByTheFirstWinsATie()
    {
        ListValue items = V.L(V.M(("n", V.S("a")), ("v", V.I(2))), V.M(("n", V.S("b")), ("v", V.I(5))), V.M(("n", V.S("c")), ("v", V.I(5))), V.M(("n", V.S("d")), ("v", V.I(2))));
        FunctionValue key = V.Fn(args => ((MapValue)args[0]).Get("v"));
        V.Eq(V.S("b"), fixture.Operations.GetMember(await fixture.Method(items, "MaximumBy", key), "n"));
        V.Eq(V.S("a"), fixture.Operations.GetMember(await fixture.Method(items, "MinimumBy", key), "n"));
        V.Eq(V.Null, await fixture.Method(V.L(), "MaximumBy", key));
        V.Eq(V.Null, await fixture.Method(V.L(), "MinimumBy", key));
    }

    [Fact]
    public async Task SumMinimumAndMaximum()
    {
        V.Eq(V.I(6), await fixture.Method(V.Ints(1, 2, 3), "Sum"));
        V.Eq(V.F(3.5), await fixture.Method(V.L(V.I(1), V.F(2.5)), "Sum"));
        V.Eq(V.I(0), await fixture.Method(V.Ints(), "Sum"));
        V.Eq(V.Sec(3), await fixture.Method(V.L(V.Sec(1), V.Sec(2)), "Sum"));
        V.Eq(V.I(12), await fixture.Method(V.Ints(1, 2, 3), "Sum", V.Fn(items => V.I(((IntegerValue)items[0]).Value * 2))));
        await V.ThrowsTask("TypeError", async () => await fixture.Method(V.Strings("a", "b"), "Sum"));
        V.Eq(V.I(1), await fixture.Method(V.Ints(3, 1, 2), "Minimum"));
        V.Eq(V.I(3), await fixture.Method(V.Ints(3, 1, 2), "Maximum"));
        V.Eq(V.Null, await fixture.Method(V.Ints(), "Minimum"));
        V.Eq(V.Null, await fixture.Method(V.Ints(), "Maximum"));
        V.Eq(V.Sec(2), await fixture.Method(V.L(V.Sec(1), V.Sec(2)), "Maximum"));
    }

    [Fact]
    public async Task DistinctKeepsFirstOccurrencesAndToSetDeduplicates()
    {
        V.Eq(V.L(V.I(1), V.S("1"), V.I(2)), await fixture.Method(V.L(V.I(1), V.S("1"), V.F(1), V.I(2), V.I(2)), "Distinct"));
        SetValue set = (SetValue)await fixture.Method(V.Ints(1, 1, 2), "ToSet");
        Assert.Equal(2, set.Count);
    }

    [Fact]
    public async Task GroupByGroupsByTheTextOfTheKey()
    {
        MapValue groups = (MapValue)await fixture.Method(V.Ints(1, 2, 3, 4, 5), "GroupBy", V.Fn(items => V.B(((IntegerValue)items[0]).Value % 2 == 0)));
        V.Eq(V.M(("false", V.Ints(1, 3, 5)), ("true", V.Ints(2, 4))), groups);
        MapValue byInteger = (MapValue)await fixture.Method(V.Ints(1, 2, 1), "GroupBy", V.Fn(items => items[0]));
        Assert.Equal(["1", "2"], byInteger.Entries.Keys);
    }

    [Fact]
    public async Task ZipPairsUpToTheShorterList()
        => V.Eq(V.L(V.L(V.I(1), V.S("a")), V.L(V.I(2), V.S("b"))), await fixture.Method(V.Ints(1, 2, 3), "Zip", V.Strings("a", "b")));

    [Fact]
    public async Task SlicingHelpers()
    {
        ListValue list = V.Ints(1, 2, 3, 4, 5);
        V.Eq(V.Ints(1, 2), await fixture.Method(list, "Take", V.I(2)));
        V.Eq(V.Ints(3, 4, 5), await fixture.Method(list, "Skip", V.I(2)));
        V.Eq(V.Ints(4, 5), await fixture.Method(list, "TakeLast", V.I(2)));
        V.Eq(V.Ints(1, 2, 3), await fixture.Method(list, "SkipLast", V.I(2)));
        V.Eq(V.Ints(1, 2, 3, 4, 5), await fixture.Method(list, "Take", V.I(99)));
        V.Eq(V.L(V.Ints(1, 2), V.Ints(3, 4), V.Ints(5)), await fixture.Method(list, "Chunk", V.I(2)));
        V.Eq(V.Ints(1, 2, 3), await fixture.Method(V.L(V.I(1), V.Ints(2, 3)), "Flatten"));
        await V.ThrowsTask("ValueError", async () => await fixture.Method(list, "Take", V.I(-1)));
        await V.ThrowsTask("ValueError", async () => await fixture.Method(list, "Chunk", V.I(0)));
    }

    [Fact]
    public async Task CloneIsShallowUnlessDeep()
    {
        ListValue inner = V.Ints(1);
        ListValue list = V.L(inner);
        ListValue shallow = (ListValue)await fixture.Method(list, "Clone");
        ListValue deep = (ListValue)await fixture.Method(list, "Clone", V.B(true));
        inner.Add(V.I(2));
        V.Eq(V.Ints(1, 2), shallow[0]);
        V.Eq(V.Ints(1), deep[0]);
        Assert.NotSame(list, shallow);
    }

    [Fact]
    public async Task CallbacksSeeASnapshotWhenTheListIsModified()
    {
        ListValue list = V.Ints(1, 2);
        await fixture.Method(list, "ForEach", V.Fn(items =>
        {
            list.Add(V.I(9));
            return V.Null;
        }));
        Assert.Equal(4, list.Count);
    }
}
