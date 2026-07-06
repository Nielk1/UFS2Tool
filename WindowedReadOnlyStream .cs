using System;
using System.IO;

namespace UFS2Tool;

public sealed class WindowedReadOnlyStream : Stream
{
    private readonly Stream _baseStream;
    private readonly long _startOffset;
    private readonly long _length;
    private long _position;
    private bool _disposed;

    public WindowedReadOnlyStream(Stream baseStream, long startOffset, long length)
    {
        _baseStream = baseStream ?? throw new ArgumentNullException(nameof(baseStream));

        if (!baseStream.CanRead)
            throw new ArgumentException("Base stream must be readable.", nameof(baseStream));

        if (!baseStream.CanSeek)
            throw new ArgumentException("Base stream must be seekable.", nameof(baseStream));

        if (startOffset < 0)
            throw new ArgumentOutOfRangeException(nameof(startOffset), "Start offset cannot be negative.");

        if (length < 0)
            throw new ArgumentOutOfRangeException(nameof(length), "Length cannot be negative.");

        if (startOffset > baseStream.Length)
            throw new ArgumentOutOfRangeException(nameof(startOffset), "Start offset is beyond the end of the base stream.");

        if (length > baseStream.Length - startOffset)
            throw new ArgumentOutOfRangeException(nameof(length), "Window extends beyond the end of the base stream.");

        _startOffset = startOffset;
        _length = length;
        _position = 0;
    }

    public override bool CanRead => !_disposed && _baseStream.CanRead;

    public override bool CanSeek => !_disposed && _baseStream.CanSeek;

    public override bool CanWrite => false;

    public override long Length
    {
        get
        {
            ThrowIfDisposed();
            return _length;
        }
    }

    public override long Position
    {
        get
        {
            ThrowIfDisposed();
            return _position;
        }
        set => Seek(value, SeekOrigin.Begin);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ThrowIfDisposed();

        if (buffer == null)
            throw new ArgumentNullException(nameof(buffer));

        if (offset < 0)
            throw new ArgumentOutOfRangeException(nameof(offset));

        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count));

        if (buffer.Length - offset < count)
            throw new ArgumentException("Offset and count exceed the buffer bounds.");

        if (_position >= _length)
            return 0;

        long remaining = _length - _position;
        if (count > remaining)
            count = (int)Math.Min(count, remaining);

        _baseStream.Position = _startOffset + _position;

        int bytesRead = _baseStream.Read(buffer, offset, count);
        _position += bytesRead;

        return bytesRead;
    }

#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
    public override int Read(Span<byte> buffer)
    {
        ThrowIfDisposed();

        if (_position >= _length)
            return 0;

        long remaining = _length - _position;
        if (buffer.Length > remaining)
            buffer = buffer[..(int)Math.Min(buffer.Length, remaining)];

        _baseStream.Position = _startOffset + _position;

        int bytesRead = _baseStream.Read(buffer);
        _position += bytesRead;

        return bytesRead;
    }
#endif

    public override long Seek(long offset, SeekOrigin origin)
    {
        ThrowIfDisposed();

        long newPosition = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => _length + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };

        if (newPosition < 0)
            throw new IOException("Cannot seek before the beginning of the stream window.");

        if (newPosition > _length)
            throw new IOException("Cannot seek beyond the end of the stream window.");

        _position = newPosition;
        return _position;
    }

    public override void Flush()
    {
        ThrowIfDisposed();

        // Read-only stream. No buffered data to flush.
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException("This stream is read-only.");
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException("This stream is read-only.");
    }

#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        throw new NotSupportedException("This stream is read-only.");
    }
#endif

    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
                _baseStream.Dispose();

            _disposed = true;
        }

        base.Dispose(disposing);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(WindowedReadOnlyStream));
    }
}