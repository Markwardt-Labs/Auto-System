namespace Markwardt.ControlScript.Tests;

public sealed class OnDemandConsoleTests
{
    public OnDemandConsoleTests()
        => console = new OnDemandConsole(_ => Answer(), error);

    private readonly Queue<(string Text, bool End)> pieces = new();
    private readonly StringWriter error = new();
    private readonly OnDemandConsole console;
    private int requests;

    private void Answer()
    {
        requests++;
        if (pieces.TryDequeue(out (string Text, bool End) piece))
        {
            console.Supply(piece.Text, piece.End);
        }
    }

    private void Client(params string[] texts)
    {
        foreach (string text in texts)
        {
            pieces.Enqueue((text, false));
        }

        pieces.Enqueue((string.Empty, true));
    }

    private async Task<List<string>> Lines()
    {
        List<string> lines = [];
        while (await console.ReadLine() is { } line)
        {
            lines.Add(line);
        }

        return lines;
    }

    [Fact]
    public async Task TheRequestIsGivenTheConsoleThatAsks()
    {
        OnDemandConsole answered = new(asking => asking.Supply("one\n", false), error);

        Assert.Equal("one", await answered.ReadLine());
    }

    [Fact]
    public void NothingIsAskedForUntilTheScriptReads()
    {
        Client("one\n");

        Assert.True(console.IsAttached);
        Assert.Equal(0, requests);
    }

    [Fact]
    public async Task APieceWithSeveralLinesIsAskedForOnce()
    {
        Client("one\ntwo\n");

        Assert.Equal("one", await console.ReadLine());
        Assert.Equal("two", await console.ReadLine());
        Assert.Equal(1, requests);
    }

    [Theory]
    [InlineData("a\nb\n", "a|b")]
    [InlineData("a\r\nb\r\n", "a|b")]
    [InlineData("a\rb\r", "a|b")]
    [InlineData("a\n\nb", "a||b")]
    [InlineData("\r\n\r\n", "|")]
    [InlineData("last", "last")]
    public async Task LinesEndAsTheyDoForAStreamHoweverTheTextIsSplit(string text, string expected)
    {
        Client([.. text.Select(character => character.ToString())]);

        Assert.Equal(expected, string.Join("|", await Lines()));
    }

    [Theory]
    [InlineData("a\nb\n", "a|b")]
    [InlineData("a\r\nb\r\n", "a|b")]
    [InlineData("a\n\nb", "a||b")]
    public async Task LinesEndAsTheyDoForAStreamInOnePiece(string text, string expected)
    {
        Client(text);

        Assert.Equal(expected, string.Join("|", await Lines()));
    }

    [Fact]
    public async Task ALineIsGivenAsSoonAsItEnds()
    {
        pieces.Enqueue(("fir", false));
        pieces.Enqueue(("st\r", false));

        Assert.Equal("first", await console.ReadLine());
        Assert.Equal(2, requests);
    }

    [Fact]
    public async Task AfterTheEndEveryReadFindsNothingWithoutAsking()
    {
        Client();

        Assert.Null(await console.ReadLine());
        Assert.Null(await console.ReadLine());
        Assert.Equal(string.Empty, await console.ReadAll());
        Assert.Equal(1, requests);
    }

    [Fact]
    public async Task ReadAllGivesTheTextAsItIs()
    {
        Client("a\r\n", "b\n", "c");

        Assert.Equal("a\r\nb\nc", await console.ReadAll());
    }

    [Fact]
    public async Task ReadAllGivesWhatTheLinesBeforeItLeft()
    {
        Client("one\r", "\ntwo\nthree", "\nfour");

        Assert.Equal("one", await console.ReadLine());
        Assert.Equal("two\nthree\nfour", await console.ReadAll());
    }

    [Fact]
    public async Task AReadGivenUpOnLeavesItsTextForTheNextWithoutAskingAgain()
    {
        using CancellationTokenSource cancellation = new();
        pieces.Enqueue(("par", false));
        Task<string?> abandoned = console.ReadLine(cancellation.Token).AsTask();
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => abandoned);

        console.Supply("tial\n", false);

        Assert.Equal("partial", await console.ReadLine());
        Assert.Equal(2, requests);
    }

    [Fact]
    public async Task ErrorTextIsWrittenAsALine()
    {
        await console.WriteError("careful");

        Assert.Equal("careful" + Environment.NewLine, error.ToString());
    }
}
