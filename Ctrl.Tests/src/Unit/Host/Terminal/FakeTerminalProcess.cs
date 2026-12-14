namespace Markwardt.ControlScript.Tests;

internal sealed class FakeTerminalProcess : ITerminalProcess
{
    private sealed class ChannelStream(ChannelReader<byte[]> reader) : Stream
    {
        private byte[] pending = [];
        private int position;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (position >= pending.Length)
            {
                if (!await reader.WaitToReadAsync(cancellationToken))
                {
                    return 0;
                }

                pending = await reader.ReadAsync(cancellationToken);
                position = 0;
            }

            int count = Math.Min(buffer.Length, pending.Length - position);
            pending.AsMemory(position, count).CopyTo(buffer);
            position += count;
            return count;
        }

        public override int Read(byte[] buffer, int offset, int count)
            => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin)
            => throw new NotSupportedException();

        public override void SetLength(long value)
            => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
            => throw new NotSupportedException();
    }

    public FakeTerminalProcess()
        => Output = new ChannelStream(output.Reader);

    private readonly Channel<byte[]> output = Channel.CreateUnbounded<byte[]>();
    private readonly TaskCompletionSource<int> exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<byte> written = [];

    public Stream Output { get; }

    public Task<int> Exit => exit.Task;

    public bool Killed { get; private set; }

    public bool Disposed { get; private set; }

    public List<(int Columns, int Rows)> Resizes { get; } = [];

    public string Written
    {
        get
        {
            lock (written)
            {
                return Encoding.UTF8.GetString([.. written]);
            }
        }
    }

    public void Emit(string text)
        => output.Writer.TryWrite(Encoding.UTF8.GetBytes(text));

    public void End(int code)
    {
        output.Writer.TryComplete();
        exit.TrySetResult(code);
    }

    public bool Full { get; set; }

    public bool Write(ReadOnlySpan<byte> data)
    {
        if (Full)
        {
            return false;
        }

        lock (written)
        {
            written.AddRange(data.ToArray());
        }

        return true;
    }

    public void Resize(int columns, int rows)
        => Resizes.Add((columns, rows));

    public void Kill()
    {
        Killed = true;
        End(137);
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}
