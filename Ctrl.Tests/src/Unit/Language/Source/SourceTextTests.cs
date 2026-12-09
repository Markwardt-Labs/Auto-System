namespace Markwardt.ControlScript.Tests;

public sealed class SourceTextTests
{
    [Fact]
    public void LocationsAreOneBasedAndCountScalars()
    {
        SourceText source = new("File.ctrl", "ab\n\U0001F600x\r\nz");

        SourceLocation x = source.GetLocation(source.Text.IndexOf('x'));
        SourceLocation z = source.GetLocation(source.Text.IndexOf('z'));

        Assert.Equal((1, 1, 0), (source.GetLocation(0).Line, source.GetLocation(0).Column, source.GetLocation(0).Offset));
        Assert.Equal((2, 2), (x.Line, x.Column));
        Assert.Equal((3, 1), (z.Line, z.Column));
    }

    [Fact]
    public void SpanCoversStartAndEnd()
    {
        SourceText source = new("File.ctrl", "hello world\n");

        SourceSpan span = source.GetSpan(6, 11);

        Assert.Equal("File.ctrl", span.File);
        Assert.Equal((1, 7, 1, 12), (span.Line, span.Column, span.EndLine, span.EndColumn));
        Assert.Equal(5, span.Length);
        Assert.Equal("File.ctrl:1:7", span.ToString());
    }

    [Fact]
    public void SpansCombineIntoTheirUnion()
    {
        SourceText source = new("File.ctrl", "hello world\n");

        SourceSpan union = source.GetSpan(6, 11).Through(source.GetSpan(0, 5));

        Assert.Equal(0, union.Start.Offset);
        Assert.Equal(11, union.End.Offset);
    }

    [Fact]
    public void LineTextHasNoLineEnding()
    {
        SourceText source = new("File.ctrl", "one\r\ntwo\nthree");

        Assert.Equal(3, source.LineCount);
        Assert.Equal("one", source.GetLineText(1));
        Assert.Equal("two", source.GetLineText(2));
        Assert.Equal("three", source.GetLineText(3));
        Assert.Equal("", source.GetLineText(4));
    }

    [Fact]
    public void OffsetsBeyondTheTextAreClamped()
    {
        SourceText source = new("File.ctrl", "ab");

        Assert.Equal(2, source.GetLocation(99).Offset);
    }
}
