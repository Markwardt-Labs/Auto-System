namespace Markwardt.AutoSystem.Tests;

public sealed class VoiceTests : IDisposable
{
    private readonly TempFolder folder = new();
    private readonly Mock<IRecorder> recorder = new();
    private readonly Mock<ISpeechModel> model = new();
    private readonly Mock<ITranscriber> transcriber = new();
    private readonly StringWriter output = new();
    private readonly StringWriter error = new();

    public void Dispose()
        => folder.Dispose();

    private Task<int> Run(params string[] arguments)
        => new VoiceCommand(recorder.Object, new Recording(), model.Object, transcriber.Object).Run(arguments, new StringReader("\n"), output, error);

    private void Records(int bytes)
        => recorder.Setup(item => item.Record(It.IsAny<IReadOnlyList<string>>(), It.IsAny<Task>(), It.IsAny<CancellationToken>())).ReturnsAsync(new byte[bytes]);

    [Fact]
    public async Task WhatWasSaidIsWrittenDown()
    {
        Records(32000);
        model.Setup(item => item.Get(error, It.IsAny<CancellationToken>())).ReturnsAsync("model.bin");
        transcriber.Setup(item => item.Transcribe("model.bin", It.Is<ReadOnlyMemory<float>>(samples => samples.Length == 16000), It.IsAny<CancellationToken>())).ReturnsAsync("open notes");

        Assert.Equal(0, await Run("listen", "--", "pw-record", "-"));

        Assert.Equal("open notes\n", output.ToString());
        recorder.Verify(item => item.Record(It.Is<IReadOnlyList<string>>(command => command.SequenceEqual(new[] { "pw-record", "-" })), It.IsAny<Task>(), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task ASlipOfTheKeyIsNotTranscribed()
    {
        Records(100);
        Assert.Equal(0, await Run("listen", "--", "record"));
        Assert.Empty(output.ToString());
        transcriber.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task FailuresAndWrongArgumentsAreReported()
    {
        Assert.Equal(2, await Run("listen"));
        recorder.Setup(item => item.Record(It.IsAny<IReadOnlyList<string>>(), It.IsAny<Task>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("no microphone"));
        Assert.Equal(1, await Run("listen", "--", "record"));
        Assert.Contains("no microphone", error.ToString());
    }

    [Fact]
    public void SamplesAreReadFromBareWavAndAuRecordings()
    {
        Recording recording = new();
        Assert.Equal([0.5f, -0.5f], recording.Samples([0, 0x40, 0, 0xC0]));
        byte[] wav = [.. "RIFF"u8, 0, 0, 0, 0, .. "WAVEdata"u8, 4, 0, 0, 0, 0, 0x40, 0, 0xC0];
        Assert.Equal([0.5f, -0.5f], recording.Samples(wav));
        byte[] au = [.. ".snd"u8, 0, 0, 0, 24, 0, 0, 0, 4, 0, 0, 0, 3, 0, 0, 0x3E, 0x80, 0, 0, 0, 1, 0x40, 0, 0xC0, 0];
        Assert.Equal([0.5f, -0.5f], recording.Samples(au));
        Assert.Empty(recording.Samples("RIFF"u8));
    }

    [Fact]
    public async Task TheModelIsDownloadedOnce()
    {
        int downloads = 0;
        SpeechModel speech = new(folder.File("voice"), _ => Task.FromResult<Stream>(new MemoryStream([1, 2, 3, (byte)++downloads])));
        string path = await speech.Get(error);
        Assert.Equal(path, await speech.Get(error));
        Assert.Equal(1, downloads);
        Assert.Equal([1, 2, 3, 1], await File.ReadAllBytesAsync(path));
        Assert.Contains("Downloading", error.ToString());
        Assert.Equal(path, Assert.Single(Directory.GetFiles(folder.File("voice"))));
    }

    [Fact]
    public async Task ARecorderRunsUntilToldToStop()
    {
        TaskCompletionSource stop = new();
        Task<byte[]> recording = new Recorder().Record(["sh", "-c", "printf abcd; exec sleep 30"], stop.Task);
        await Task.Delay(300);
        stop.SetResult();
        Assert.Equal("abcd"u8.ToArray(), await recording.WaitAsync(TimeSpan.FromSeconds(10)));
        await Assert.ThrowsAsync<IOException>(() => new Recorder().Record(["sh", "-c", "exit 1"], new TaskCompletionSource().Task));
    }

    [Fact]
    public async Task ADownloadIsNotLeftBehindWhenRecordingFails()
    {
        bool ended = false;
        model.Setup(item => item.Get(error, It.IsAny<CancellationToken>())).Returns<TextWriter, CancellationToken>(async (_, cancellation) =>
        {
            try
            {
                await Task.Delay(Timeout.Infinite, cancellation);
                return "model.bin";
            }
            finally
            {
                await Task.Delay(50, CancellationToken.None);
                ended = true;
            }
        });
        recorder.Setup(item => item.Record(It.IsAny<IReadOnlyList<string>>(), It.IsAny<Task>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("no microphone"));

        Assert.Equal(1, await Run("listen", "--", "record").WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.True(ended);
    }
}
