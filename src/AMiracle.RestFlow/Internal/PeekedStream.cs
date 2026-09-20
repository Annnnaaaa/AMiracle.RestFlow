namespace AMiracle.RestFlow.Internal;

/// <summary>
/// Read-only forward stream that replays a single already-consumed byte ahead of
/// <see cref="_inner"/>. Used to tell an empty response body apart from a non-empty one
/// without buffering the whole payload: we read one byte, and if it turns out the body has
/// content we hand the serializer a stream that still starts at byte zero.
/// </summary>
internal sealed class PeekedStream : Stream
{
    private readonly Stream _inner;
    private readonly byte _first;
    private bool _firstConsumed;

    private PeekedStream(Stream inner, byte first)
    {
        _inner = inner;
        _first = first;
    }

    /// <summary>
    /// Read the first byte of <paramref name="stream"/>. Returns <c>null</c> (and disposes
    /// <paramref name="stream"/>) when the stream is empty; otherwise returns a stream
    /// positioned at the beginning.
    /// </summary>
    public static async ValueTask<Stream?> OpenIfNonEmptyAsync(Stream stream, CancellationToken cancellationToken)
    {
        var buffer = new byte[1];
        int read = await stream.ReadAsync(buffer.AsMemory(0, 1), cancellationToken).ConfigureAwait(false);
        if (read == 0)
        {
            await stream.DisposeAsync().ConfigureAwait(false);
            return null;
        }
        return new PeekedStream(stream, buffer[0]);
    }

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
        => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        if (buffer.Length == 0) return 0;
        if (_firstConsumed) return _inner.Read(buffer);

        _firstConsumed = true;
        buffer[0] = _first;
        return 1;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (buffer.Length == 0) return 0;
        if (_firstConsumed) return await _inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);

        _firstConsumed = true;
        buffer.Span[0] = _first;
        return 1;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing) _inner.Dispose();
        base.Dispose(disposing);
    }

    public override ValueTask DisposeAsync() => _inner.DisposeAsync();
}
