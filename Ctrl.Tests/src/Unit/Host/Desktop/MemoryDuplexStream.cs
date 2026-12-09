namespace Markwardt.ControlScript.Tests;

internal sealed class MemoryDuplexStream : Stream
{
    private readonly Channel<byte[]> incoming;
    private readonly Channel<byte[]> outgoing;
    private byte[] pending = [];
    private int offset;

    private MemoryDuplexStream(Channel<byte[]> incoming, Channel<byte[]> outgoing)
    {
        this.incoming = incoming;
        this.outgoing = outgoing;
    }

    public static (MemoryDuplexStream Client, MemoryDuplexStream Server) Pair()
    {
        Channel<byte[]> a = Channel.CreateUnbounded<byte[]>();
        Channel<byte[]> b = Channel.CreateUnbounded<byte[]>();
        return (new MemoryDuplexStream(a, b), new MemoryDuplexStream(b, a));
    }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        while (offset >= pending.Length)
        {
            if (!await incoming.Reader.WaitToReadAsync(cancellationToken))
            {
                return 0;
            }

            if (incoming.Reader.TryRead(out byte[]? chunk))
            {
                pending = chunk;
                offset = 0;
            }
        }

        int count = Math.Min(buffer.Length, pending.Length - offset);
        pending.AsMemory(offset, count).CopyTo(buffer);
        offset += count;
        return count;
    }

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => await ReadAsync(buffer.AsMemory(offset, count), cancellationToken);

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (!outgoing.Writer.TryWrite(buffer.ToArray()))
        {
            throw new IOException("The peer closed the stream");
        }

        return ValueTask.CompletedTask;
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override int Read(byte[] buffer, int offset, int count)
        => ReadAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();

    public override void Write(byte[] buffer, int offset, int count)
        => WriteAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();

    public override void Flush()
    {
    }

    public override Task FlushAsync(CancellationToken cancellationToken)
        => Task.CompletedTask;

    public override long Seek(long offset, SeekOrigin origin)
        => throw new NotSupportedException();

    public override void SetLength(long value)
        => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        outgoing.Writer.TryComplete();
        base.Dispose(disposing);
    }
}
