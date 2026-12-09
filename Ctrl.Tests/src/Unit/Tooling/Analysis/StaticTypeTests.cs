namespace Markwardt.ControlScript.Tests;

public sealed class StaticTypeTests
{
    [Fact]
    public void Unknown_accepts_and_is_accepted_by_everything()
    {
        Assert.True(StaticType.Unknown.Accepts(StaticType.String));
        Assert.True(StaticType.String.Accepts(StaticType.Unknown));
        Assert.False(StaticType.Unknown.IsKnown);
    }

    [Fact]
    public void An_integer_is_accepted_where_a_float_is_expected_but_not_the_reverse()
    {
        Assert.True(StaticType.Float.Accepts(StaticType.Integer));
        Assert.False(StaticType.Integer.Accepts(StaticType.Float));
    }

    [Fact]
    public void Number_accepts_integers_and_floats()
    {
        Assert.True(StaticType.Number.Accepts(StaticType.Integer));
        Assert.True(StaticType.Number.Accepts(StaticType.Float));
        Assert.False(StaticType.Number.Accepts(StaticType.String));
    }

    [Fact]
    public void Different_primitives_do_not_match()
        => Assert.False(StaticType.String.Accepts(StaticType.Integer));

    [Fact]
    public void A_nullable_type_accepts_null_and_its_base()
    {
        StaticType nullable = StaticType.String.OrNull();
        Assert.True(nullable.Accepts(StaticType.Null));
        Assert.True(nullable.Accepts(StaticType.String));
        Assert.False(StaticType.String.Accepts(StaticType.Null));
        Assert.True(nullable.IsNullable);
    }

    [Fact]
    public void A_possibly_null_value_is_accepted_where_a_non_null_type_is_expected()
        => Assert.True(StaticType.String.Accepts(StaticType.String.OrNull()));

    [Fact]
    public void A_value_that_is_only_null_is_not_accepted_for_a_non_null_type()
        => Assert.False(StaticType.String.Accepts(StaticType.Null));

    [Fact]
    public void A_union_accepts_any_member()
    {
        StaticType union = StaticType.Union(StaticType.String, StaticType.Integer);
        Assert.True(union.Accepts(StaticType.Integer));
        Assert.False(union.Accepts(StaticType.Boolean));
        Assert.True(union.Accepts(StaticType.Union(StaticType.String, StaticType.Integer)));
    }

    [Fact]
    public void Unions_flatten_and_remove_duplicates()
    {
        StaticType union = StaticType.Union(StaticType.Union(StaticType.String, StaticType.Integer), StaticType.String);
        Assert.Equal(2, union.Arguments.Count);
        Assert.Equal(StaticType.String.Describe(), StaticType.Union(StaticType.String, StaticType.String).Describe());
    }

    [Fact]
    public void A_union_with_an_unknown_member_is_unknown()
        => Assert.False(StaticType.Union(StaticType.String, StaticType.Unknown).IsKnown);

    [Fact]
    public void Lists_compare_by_element_type()
    {
        Assert.True(StaticType.ListOf(StaticType.String).Accepts(StaticType.ListOf(StaticType.String)));
        Assert.False(StaticType.ListOf(StaticType.String).Accepts(StaticType.ListOf(StaticType.Integer)));
        Assert.True(StaticType.ListOf(StaticType.Unknown).Accepts(StaticType.ListOf(StaticType.Integer)));
        Assert.False(StaticType.ListOf(StaticType.String).Accepts(StaticType.MapOf(StaticType.String)));
    }

    [Fact]
    public void Enumerations_records_and_handles_compare_by_name()
    {
        Assert.True(StaticType.EnumerationOf("Page").Accepts(StaticType.EnumerationOf("Page")));
        Assert.False(StaticType.EnumerationOf("Page").Accepts(StaticType.EnumerationOf("Mode")));
        Assert.False(StaticType.EnumerationOf("Page").Accepts(StaticType.String));
        Assert.True(StaticType.RecordOf("Window").Accepts(StaticType.HandleOf("Window")));
        Assert.False(StaticType.RecordOf("A").Accepts(StaticType.RecordOf("B")));
    }

    [Fact]
    public void Without_null_removes_the_null_member()
    {
        Assert.Equal("String", StaticType.String.OrNull().WithoutNull().Describe());
        Assert.Equal("String", StaticType.String.WithoutNull().Describe());
    }

    [Fact]
    public void Describes_types_the_way_annotations_are_written()
    {
        Assert.Equal("Any", StaticType.Unknown.Describe());
        Assert.Equal("Integer", StaticType.Integer.Describe());
        Assert.Equal("List", StaticType.ListOf(StaticType.Unknown).Describe());
        Assert.Equal("List<String>", StaticType.ListOf(StaticType.String).Describe());
        Assert.Equal("Map<Integer>", StaticType.MapOf(StaticType.Integer).Describe());
        Assert.Equal("String?", StaticType.String.OrNull().Describe());
        Assert.Equal("Integer | String", StaticType.Union(StaticType.Integer, StaticType.String).Describe());
        Assert.Equal("Page", StaticType.EnumerationOf("Page").Describe());
        Assert.Equal("Integer | Float", StaticType.Number.Describe());
    }

    [Fact]
    public void Element_is_the_list_or_map_value_type()
    {
        Assert.Equal("String", StaticType.ListOf(StaticType.String).Element.Describe());
        Assert.Equal("Integer", StaticType.MapOf(StaticType.Integer).Element.Describe());
        Assert.False(StaticType.String.Element.IsKnown);
    }

    [Fact]
    public void An_unknown_type_cannot_become_nullable()
        => Assert.False(StaticType.Unknown.OrNull().IsKnown);
}
