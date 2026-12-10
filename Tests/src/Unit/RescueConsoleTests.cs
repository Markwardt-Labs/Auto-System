namespace Markwardt.AutoSystem.Tests;

public sealed class RescueConsoleTests : IDisposable
{
    private readonly TempFolder folder = new();
    private readonly StringWriter screen = new();
    private readonly Keys keys = new();

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public async Task EditsALine()
    {
        keys.Type("helq");
        keys.Press(ConsoleKey.Backspace);
        keys.Type("lo\r");

        Assert.Equal("hello", await Console().ReadLine("> "));
        Assert.Contains("\b \b", screen.ToString());
    }

    [Fact]
    public async Task ErasesAcrossAWrappedLine()
    {
        keys.Width = 5;
        keys.Type("abcd");
        keys.Press(ConsoleKey.Backspace);
        keys.Press(ConsoleKey.Backspace);
        keys.Type("\r");

        Assert.Equal("ab", await Console().ReadLine("> "));
        Assert.Contains("c\r\nd\b \b\e[A\e[5G \e[5G", screen.ToString());
    }

    [Fact]
    public async Task EscapeGivesNothingAndControlUStartsOver()
    {
        keys.Type("abc");
        keys.Press(ConsoleKey.Escape);
        keys.Type("abc");
        keys.Press(ConsoleKey.U, '\u0015', control: true);
        keys.Type("d\r");
        RescueConsole console = Console();

        Assert.Null(await console.ReadLine("> "));
        Assert.Equal("d", await console.ReadLine("> "));
    }

    [Fact]
    public async Task HidesSecrets()
    {
        keys.Type("pw\r");

        Assert.Equal("pw", await Console().ReadLine("Password: ", secret: true));
        Assert.Contains("**", screen.ToString());
        Assert.DoesNotContain("pw", screen.ToString());
    }

    [Fact]
    public async Task KeepsWhatWasTypedWhileWatchingForEscape()
    {
        RescueConsole console = Console();
        keys.Type("hi");
        Assert.False(await console.Interrupted());
        keys.Type("\r");

        Assert.Equal("hi", await console.ReadLine("> "));

        keys.Press(ConsoleKey.C, '\u0003', control: true);
        Assert.True(await console.Interrupted());
    }

    [Fact]
    public async Task AsksForThePasswordAfterTheTerminalWasLeft()
    {
        LockPassword password = new(folder.File("lock"), 1);
        await password.Set("secret");
        File.WriteAllText(folder.File("active"), "tty3\n");
        ConsoleGuard guard = new(password, "tty3", folder.File("active"));
        RescueConsole console = new(keys, screen, guard, TimeSpan.FromMilliseconds(1));

        keys.Type("wrong\rsecret\r");
        await console.Unlock();
        Assert.Contains("That is not the password.", screen.ToString());

        File.WriteAllText(folder.File("active"), "tty1\n");
        Task<string?> line = console.ReadLine("> ");
        await Task.Delay(150);
        Assert.False(line.IsCompleted);
        keys.Type("secret\rhello\r");
        await Task.Delay(50);
        File.WriteAllText(folder.File("active"), "tty3\n");

        // Keys pressed while away are dropped, so they are typed again once the question shows.
        await Until(() => screen.ToString().Split("Password: ").Length == 4);
        keys.Type("secret\rhello\r");
        Assert.Equal("hello", await line.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task WaitsOnlyForEnterAndNeedsNoPasswordWithoutOne()
    {
        RescueConsole console = new(keys, screen, new ConsoleGuard(new LockPassword(folder.File("none")), "tty3"));
        Task wait = console.WaitForEnter();
        keys.Type("x\r");
        await wait.WaitAsync(TimeSpan.FromSeconds(10));
        await console.Unlock();

        Assert.DoesNotContain("Password", screen.ToString());
    }

    [Fact]
    public void CleansTextForTheScreen()
    {
        Assert.Equal("red\ntext", "\e[31mred\e[0m\n\atext".ForScreen);
        Assert.Equal("a b...", "a\nbcd".OneLine(3));
    }

    private async Task Until(Func<bool> done)
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (!done())
        {
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), "Timed out.");
            await Task.Delay(10);
        }
    }

    private RescueConsole Console()
        => new(keys, screen, null);

    private sealed class Keys : IKeySource
    {
        private readonly ConcurrentQueue<ConsoleKeyInfo> queue = new();

        public int Width { get; set; } = 80;

        public ConsoleKeyInfo? Poll()
            => queue.TryDequeue(out ConsoleKeyInfo key) ? key : null;

        public void Press(ConsoleKey key, char character = '\0', bool control = false)
            => queue.Enqueue(new ConsoleKeyInfo(character, key, false, false, control));

        public void Type(string text)
        {
            foreach (char character in text)
            {
                Press(character == '\r' ? ConsoleKey.Enter : ConsoleKey.A, character);
            }
        }
    }
}
