namespace Art.Common.IO;

/// <summary>
/// Represents a stream that acts as a limited-range proxy for another stream.
/// </summary>
public class OffsetStream : Stream
{
    /// <summary>
    /// Base stream for this wrapper stream.
    /// </summary>
    public Stream BaseStream => _baseStream;

    /// <summary>
    /// Offset in base stream in this wrapper stream (only available if <see cref="CanSeek"/> is true).
    /// </summary>
    public long Offset => CanSeek ? _offset : throw new NotSupportedException();

    /// <summary>
    /// If true, enforces stream position for object before reads.
    /// </summary>
    public readonly bool Isolate;

    private readonly Stream _baseStream;
    private readonly long _offset;
    private long _position;
    private readonly Lock _lock = new();

    /// <summary>
    /// Creates a proxy from the current position.
    /// </summary>
    /// <param name="baseStream">Stream to wrap.</param>
    /// <param name="isolate">If true, enforces stream position for object before reads.</param>
    public OffsetStream(Stream baseStream, bool isolate = true)
    {
        if (isolate && !baseStream.CanSeek)
        {
            throw new ArgumentException("Cannot set isolate if stream is not seekable");
        }
        Isolate = isolate;
        _position = 0;
        _baseStream = baseStream;
        if (baseStream.CanSeek)
        {
            _offset = baseStream.Position;
        }
    }

    /// <inheritdoc />
    public override bool CanRead => _baseStream.CanRead;

    /// <inheritdoc />
    public override bool CanSeek => _baseStream.CanSeek;

    /// <inheritdoc />
    public override bool CanWrite => _baseStream.CanWrite;

    /// <inheritdoc />
    public override long Length => _baseStream.Length - _offset;

    /// <inheritdoc />
    public override long Position
    {
        get => CanSeek ? _position : throw new NotSupportedException();
        set => Seek(value, SeekOrigin.Begin);
    }

    /// <inheritdoc />
    public override void Flush() => _baseStream.Flush();

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count)
    {
        if (Isolate)
        {
            lock (_lock)
            {
                if (_offset + _position != _baseStream.Position)
                {
                    _baseStream.Seek(_offset + _position, SeekOrigin.Begin);
                }
                int read = _baseStream.Read(buffer, offset, count);
                _position += read;
                return read;
            }
        }
        {
            int read = _baseStream.Read(buffer, offset, count);
            _position += read;
            return read;
        }
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin)
    {
        if (!CanSeek)
        {
            throw new NotSupportedException();
        }
        if (Isolate)
        {
            lock (_lock)
            {
                return _position = origin switch
                {
                    SeekOrigin.Begin => _baseStream.Seek(_offset + offset, SeekOrigin.Begin),
                    SeekOrigin.Current => _baseStream.Seek(_offset + _position + offset, SeekOrigin.Begin),
                    SeekOrigin.End => _baseStream.Seek(_baseStream.Length + offset, SeekOrigin.End),
                    _ => throw new ArgumentOutOfRangeException(nameof(origin))
                } - _offset;
            }
        }
        return _position = origin switch
        {
            SeekOrigin.Begin => _baseStream.Seek(_offset + offset, SeekOrigin.Begin),
            SeekOrigin.Current => _baseStream.Seek(offset, SeekOrigin.Current),
            SeekOrigin.End => _baseStream.Seek(_baseStream.Length + offset, SeekOrigin.End),
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        } - _offset;
    }

    /// <inheritdoc />
    public override void SetLength(long value)
    {
        if (value < 0)
        {
            throw new ArgumentException("Length cannot be negative");
        }
        if (Isolate)
        {
            lock (_lock)
            {
                _baseStream.SetLength(_offset + value);
                _position = Math.Min(_baseStream.Length - _offset, _position);
            }
        }
        else
        {
            _baseStream.SetLength(_offset + value);
            _position = Math.Min(_baseStream.Length - _offset, _position);
        }
    }

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count)
    {
        if (Isolate)
        {
            lock (_lock)
            {
                if (_offset + _position != _baseStream.Position)
                {
                    _baseStream.Seek(_offset + _position, SeekOrigin.Begin);
                }
                _baseStream.Write(buffer, offset, count);
                _position += count;
            }
        }
        else
        {
            _baseStream.Write(buffer, offset, count);
            _position += count;
        }
    }
}
