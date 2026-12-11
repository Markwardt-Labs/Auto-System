namespace Markwardt.ControlScript.Tests;

public sealed class StaticTypeTests
{
    [Fact]
    public void Unknown_accepts_and_is_accepted_by_everything()
    {
        Assert.True(StaticType.Unknown.Accepts(StaticType.Text));
        Assert.True(StaticType.Text.Accepts(StaticType.Unknown));
        Assert.False(StaticType.Unknown.IsKnown);
    }

    [Fact]
    public void An_integer_is_accepted_where_a_float_is_expected_but_not_the_reverse()
    {
        Assert.True(StaticType.Number.Accepts(StaticType.Integer));
        Assert.False(StaticType.Integer.Accepts(StaticType.Number));
    }

    [Fact]
    public void Number_accepts_integers_and_floats()
    {
        Assert.True(StaticType.Number.Accepts(StaticType.Integer));
        Assert.True(StaticType.Number.Accepts(StaticType.Number));
        Assert.False(StaticType.Number.Accepts(StaticType.Text));
    }

    [Fact]
    public void Different_primitives_do_not_match()
        => Assert.False(StaticType.Text.Accepts(StaticType.Integer));

    [Fact]
    public void A_nullable_type_accepts_null_and_its_base()
    {
        StaticType nullable = StaticType.Text.OrNull();
        Assert.True(nullable.Accepts(StaticType.Null));
        Assert.True(nullable.Accepts(StaticType.Text));
        Assert.False(StaticType.Text.Accepts(StaticType.Null));
        Assert.True(nullable.IsNullable);
    }

    [Fact]
    public void A_possibly_null_value_is_accepted_where_a_non_null_type_is_expected()
        => Assert.True(StaticType.Text.Accepts(StaticType.Text.OrNull()));

    [Fact]
    public void A_value_that_is_only_null_is_not_accepted_for_a_non_null_type()
        => Assert.False(StaticType.Text.Accepts(StaticType.Null));

    [Fact]
    public void A_union_accepts_any_member()
    {
        StaticType union = StaticType.Union(StaticType.Text, StaticType.Integer);
        Assert.True(union.Accepts(StaticType.Integer));
        Assert.False(union.Accepts(StaticType.Condition));
        Assert.True(union.Accepts(StaticType.Union(StaticType.Text, StaticType.Integer)));
    }

    [Fact]
    public void Unions_flatten_and_remove_duplicates()
    {
        StaticType union = StaticType.Union(StaticType.Union(StaticType.Text, StaticType.Integer), StaticType.Text);
        Assert.Equal(2, union.Arguments.Count);
        Assert.Equal(StaticType.Text.Describe(), StaticType.Union(StaticType.Text, StaticType.Text).Describe());
    }

    [Fact]
    public void A_union_with_an_unknown_member_is_unknown()
        => Assert.False(StaticType.Union(StaticType.Text, StaticType.Unknown).IsKnown);

    [Fact]
    public void Lists_compare_by_element_type()
    {
        Assert.True(StaticType.ListOf(StaticType.Text).Accepts(StaticType.ListOf(StaticType.Text)));
        Assert.False(StaticType.ListOf(StaticType.Text).Accepts(StaticType.ListOf(StaticType.Integer)));
        Assert.True(StaticType.ListOf(StaticType.Unknown).Accepts(StaticType.ListOf(StaticType.Integer)));
        Assert.False(StaticType.ListOf(StaticType.Text).Accepts(StaticType.MapOf(StaticType.Text)));
    }

    [Fact]
    public void Enumerations_records_and_handles_compare_by_name()
    {
        Assert.True(StaticType.EnumerationOf("Page").Accepts(StaticType.EnumerationOf("Page")));
        Assert.False(StaticType.EnumerationOf("Page").Accepts(StaticType.EnumerationOf("Mode")));
        Assert.False(StaticType.EnumerationOf("Page").Accepts(StaticType.Text));
        Assert.True(StaticType.RecordOf("Window").Accepts(StaticType.HandleOf("Window")));
        Assert.False(StaticType.RecordOf("A").Accepts(StaticType.RecordOf("B")));
    }

    [Fact]
    public void Without_null_removes_the_null_member()
    {
        Assert.Equal("Text", StaticType.Text.OrNull().WithoutNull().Describe());
        Assert.Equal("Text", StaticType.Text.WithoutNull().Describe());
    }

    [Fact]
    public void Describes_types_the_way_annotations_are_written()
    {
        Assert.Equal("Any", StaticType.Unknown.Describe());
        Assert.Equal("Integer", StaticType.Integer.Describe());
        Assert.Equal("List", StaticType.ListOf(StaticType.Unknown).Describe());
        Assert.Equal("List<Text>", StaticType.ListOf(StaticType.Text).Describe());
        Assert.Equal("Map<Integer>", StaticType.MapOf(StaticType.Integer).Describe());
        Assert.Equal("Text?", StaticType.Text.OrNull().Describe());
        Assert.Equal("Integer | Text", StaticType.Union(StaticType.Integer, StaticType.Text).Describe());
        Assert.Equal("Page", StaticType.EnumerationOf("Page").Describe());
        Assert.Equal("Number", StaticType.Number.Describe());
    }

    [Fact]
    public void Element_is_the_list_or_map_value_type()
    {
        Assert.Equal("Text", StaticType.ListOf(StaticType.Text).Element.Describe());
        Assert.Equal("Integer", StaticType.MapOf(StaticType.Integer).Element.Describe());
        Assert.False(StaticType.Text.Element.IsKnown);
    }

    [Fact]
    public void An_unknown_type_cannot_become_nullable()
        => Assert.False(StaticType.Unknown.OrNull().IsKnown);
}
