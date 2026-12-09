namespace Markwardt.ControlScript.Tests;

public sealed class TerminalSnapshotBuilderTests
{
    private readonly TerminalPalette palette = new();
    private readonly TerminalSnapshotBuilder builder;

    public TerminalSnapshotBuilderTests()
        => builder = new TerminalSnapshotBuilder(palette);

    private EmulatorTerminal Emulator(string output, int columns = 20, int rows = 5, int scrollback = 100)
    {
        EmulatorTerminal emulator = new(columns, rows, scrollback);
        emulator.Write(Encoding.UTF8.GetBytes(output));
        return emulator;
    }

    private TerminalSnapshotData Snapshot(string output, int columns = 20, int rows = 5, int offset = 0)
        => builder.Build(Emulator(output, columns, rows), offset, 7);

    private string TextOf(TerminalLineData line)
        => string.Concat(line.Runs.Select(run => run.Text));

    [Fact]
    public void PlainTextIsOneRunPerLineAndBlankLinesHaveNone()
    {
        TerminalSnapshotData snapshot = Snapshot("hello world\r\nsecond");
        Assert.Equal(20, snapshot.Columns);
        Assert.Equal(5, snapshot.Rows);
        Assert.Equal(5, snapshot.Lines.Count);
        TerminalRunData run = Assert.Single(snapshot.Lines[0].Runs);
        Assert.Equal(("hello world", 0, 11), (run.Text, run.Column, run.Width));
        Assert.Equal(palette.DefaultForeground, run.Foreground);
        Assert.Equal(palette.DefaultBackground, run.Background);
        Assert.False(run.Bold || run.Italic || run.Underline || run.Strike || run.Faint);
        Assert.Equal("second", Assert.Single(snapshot.Lines[1].Runs).Text);
        Assert.Empty(snapshot.Lines[2].Runs);
        Assert.Empty(snapshot.Lines[4].Runs);
        Assert.Equal(7, snapshot.Version);
    }

    [Fact]
    public void RunsSplitWhereTheAttributesChange()
    {
        TerminalSnapshotData snapshot = Snapshot("a\e[31mb\e[1mc\e[0md");
        IReadOnlyList<TerminalRunData> runs = snapshot.Lines[0].Runs;
        Assert.Equal(["a", "b", "c", "d"], runs.Select(run => run.Text));
        Assert.Equal([0, 1, 2, 3], runs.Select(run => run.Column));
        Assert.Equal(new TerminalRgb(0xcd, 0x31, 0x31), runs[1].Foreground);
        Assert.False(runs[1].Bold);
        Assert.True(runs[2].Bold);
        Assert.Equal(new TerminalRgb(0xcd, 0x31, 0x31), runs[2].Foreground);
        Assert.Equal(palette.DefaultForeground, runs[3].Foreground);
        Assert.False(runs[3].Bold);
    }

    [Fact]
    public void AdjacentCellsWithTheSameAttributesMergeIntoOneRun()
    {
        TerminalSnapshotData snapshot = Snapshot("\e[32mgreen text here\e[0m");
        TerminalRunData run = Assert.Single(snapshot.Lines[0].Runs);
        Assert.Equal("green text here", run.Text);
        Assert.Equal(new TerminalRgb(0x0d, 0xbc, 0x79), run.Foreground);
    }

    [Fact]
    public void BlankCellsBetweenWordsJoinTheRunAndTrailingBlanksAreTrimmed()
    {
        TerminalSnapshotData snapshot = Snapshot("ab   cd   ");
        TerminalRunData run = Assert.Single(snapshot.Lines[0].Runs);
        Assert.Equal("ab   cd", run.Text);
        Assert.Equal(7, run.Width);
    }

    [Fact]
    public void BlankCellsDoNotSplitRunsWhenTheirForegroundDiffers()
    {
        TerminalSnapshotData snapshot = Snapshot("a\e[31m \e[0mb");
        TerminalRunData run = Assert.Single(snapshot.Lines[0].Runs);
        Assert.Equal("a b", run.Text);
    }

    [Fact]
    public void LeadingBlanksOnTheDefaultBackgroundAreLeftOut()
    {
        TerminalSnapshotData snapshot = Snapshot("   x");
        TerminalRunData run = Assert.Single(snapshot.Lines[0].Runs);
        Assert.Equal(("x", 3, 1), (run.Text, run.Column, run.Width));
    }

    [Fact]
    public void BlankCellsWithAnotherBackgroundAreKeptAsRuns()
    {
        TerminalSnapshotData snapshot = Snapshot("\e[44m   \e[0mx");
        Assert.Equal(2, snapshot.Lines[0].Runs.Count);
        TerminalRunData blue = snapshot.Lines[0].Runs[0];
        Assert.Equal(("   ", 0, 3), (blue.Text, blue.Column, blue.Width));
        Assert.Equal(new TerminalRgb(0x24, 0x72, 0xc8), blue.Background);
        Assert.Equal(("x", 3), (snapshot.Lines[0].Runs[1].Text, snapshot.Lines[0].Runs[1].Column));
    }

    [Fact]
    public void InverseVideoSwapsTheColors()
    {
        TerminalSnapshotData snapshot = Snapshot("\e[7mhi\e[0m\e[31;47mx\e[7my");
        TerminalRunData inverse = snapshot.Lines[0].Runs[0];
        Assert.Equal(palette.DefaultBackground, inverse.Foreground);
        Assert.Equal(palette.DefaultForeground, inverse.Background);
        TerminalRunData colored = snapshot.Lines[0].Runs[1];
        Assert.Equal(new TerminalRgb(0xcd, 0x31, 0x31), colored.Foreground);
        Assert.Equal(new TerminalRgb(0xe5, 0xe5, 0xe5), colored.Background);
        TerminalRunData swapped = snapshot.Lines[0].Runs[2];
        Assert.Equal(new TerminalRgb(0xe5, 0xe5, 0xe5), swapped.Foreground);
        Assert.Equal(new TerminalRgb(0xcd, 0x31, 0x31), swapped.Background);
    }

    [Fact]
    public void ReverseScreenModeInvertsEveryCell()
    {
        TerminalSnapshotData snapshot = Snapshot("\e[?5hhi");
        TerminalRunData run = Assert.Single(snapshot.Lines[0].Runs);
        Assert.Equal(palette.DefaultBackground, run.Foreground);
        Assert.Equal(palette.DefaultForeground, run.Background);
    }

    [Fact]
    public void AttributesAreReported()
    {
        TerminalSnapshotData snapshot = Snapshot("\e[1mB\e[0m\e[3mI\e[0m\e[4mU\e[0m\e[9mS\e[0m\e[2mF");
        IReadOnlyList<TerminalRunData> runs = snapshot.Lines[0].Runs;
        Assert.True(runs[0].Bold);
        Assert.True(runs[1].Italic);
        Assert.True(runs[2].Underline);
        Assert.True(runs[3].Strike);
        Assert.True(runs[4].Faint);
    }

    [Fact]
    public void ExtendedColorsAreResolved()
    {
        TerminalSnapshotData snapshot = Snapshot("\e[38;5;196ma\e[38;2;10;20;30mb\e[48;5;21mc\e[48;2;1;2;3md");
        IReadOnlyList<TerminalRunData> runs = snapshot.Lines[0].Runs;
        Assert.Equal(new TerminalRgb(255, 0, 0), runs[0].Foreground);
        Assert.Equal(new TerminalRgb(10, 20, 30), runs[1].Foreground);
        Assert.Equal(new TerminalRgb(0, 0, 255), runs[2].Background);
        Assert.Equal(new TerminalRgb(1, 2, 3), runs[3].Background);
    }

    [Fact]
    public void WideCharactersGetOwnRunsAndCoverTwoCells()
    {
        TerminalSnapshotData snapshot = Snapshot("a中文b");
        IReadOnlyList<TerminalRunData> runs = snapshot.Lines[0].Runs;
        Assert.Equal(["a", "中", "文", "b"], runs.Select(run => run.Text));
        Assert.Equal([0, 1, 3, 5], runs.Select(run => run.Column));
        Assert.Equal([1, 2, 2, 1], runs.Select(run => run.Width));
    }

    [Fact]
    public void CursorMovementIsReported()
    {
        TerminalSnapshotData snapshot = Snapshot("\e[3;5Hx");
        Assert.Equal(2, snapshot.CursorRow);
        Assert.Equal(5, snapshot.CursorColumn);
        Assert.True(snapshot.CursorVisible);
        Assert.Equal("x", Assert.Single(snapshot.Lines[2].Runs).Text);
        Assert.Equal(4, snapshot.Lines[2].Runs[0].Column);
    }

    [Fact]
    public void ACursorTheProgramHidesIsNotVisible()
        => Assert.False(Snapshot("\e[?25l").CursorVisible);

    [Fact]
    public void ClearingTheScreenRemovesTheRuns()
    {
        TerminalSnapshotData snapshot = Snapshot("one\r\ntwo\e[2J\e[Hnew");
        Assert.Equal("new", Assert.Single(snapshot.Lines[0].Runs).Text);
        Assert.All(snapshot.Lines.Skip(1), line => Assert.Empty(line.Runs));
    }

    [Fact]
    public void ErasingToTheEndOfTheLineKeepsTheBackgroundOfTheEraseColor()
    {
        TerminalSnapshotData snapshot = Snapshot("ab\e[41m\e[K");
        TerminalRunData erased = snapshot.Lines[0].Runs[^1];
        Assert.Equal(new TerminalRgb(0xcd, 0x31, 0x31), erased.Background);
        Assert.Equal(2, erased.Column);
        Assert.Equal(18, erased.Width);
    }

    [Fact]
    public void ScrollingPushesLinesIntoTheHistory()
    {
        EmulatorTerminal emulator = Emulator("one\r\ntwo\r\nthree\r\nfour\r\nfive\r\nsix");
        TerminalSnapshotData bottom = builder.Build(emulator, 0, 1);
        Assert.Equal(["two", "three", "four", "five", "six"], bottom.Lines.Select(TextOf));
        Assert.Equal(1, bottom.ScrollbackLines);
        TerminalSnapshotData back = builder.Build(emulator, 1, 2);
        Assert.Equal(["one", "two", "three", "four", "five"], back.Lines.Select(TextOf));
        Assert.Equal(1, back.ScrollOffset);
        Assert.Equal(5, back.CursorRow);
        Assert.False(back.CursorVisible);
    }

    [Fact]
    public void TheAlternateScreenReplacesTheViewAndHasNoHistory()
    {
        EmulatorTerminal emulator = Emulator("main\e[?1049h\e[Halt");
        TerminalSnapshotData snapshot = builder.Build(emulator, 0, 1);
        Assert.Equal("alt", Assert.Single(snapshot.Lines[0].Runs).Text);
        Assert.Equal(0, snapshot.ScrollbackLines);
        emulator.Write("\e[?1049l"u8);
        Assert.Equal("main", TextOf(builder.Build(emulator, 0, 2).Lines[0]));
    }

    [Fact]
    public void TheTitleIsReported()
        => Assert.Equal("my title", Snapshot("\e]0;my title\a").Title);

    [Fact]
    public void InvisibleTextIsShownAsBlank()
        => Assert.Empty(Snapshot("\e[8msecret").Lines[0].Runs);

    [Fact]
    public void ResizingKeepsTheSnapshotConsistent()
    {
        EmulatorTerminal emulator = Emulator("hello");
        emulator.Resize(10, 3, true);
        TerminalSnapshotData snapshot = builder.Build(emulator, 0, 1);
        Assert.Equal((10, 3), (snapshot.Columns, snapshot.Rows));
        Assert.Equal(3, snapshot.Lines.Count);
        Assert.Equal("hello", TextOf(snapshot.Lines[0]));
    }
}
