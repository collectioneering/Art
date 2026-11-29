/*
Original source from:
https://github.com/Lucina/Fp/blob/main/src/Fp/SStream.cs
@72126b3

Local changes:
-Namespace change
-Adjusted xml-doc comments
 */

namespace Art.Common.IO;

/// <summary>
/// Represents a stream that acts as a limited-range proxy for another stream.
/// </summary>
public class LimitedStream : Stream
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
    private long _length;
    private long _maxLength;
    private readonly Lock _lock = new();

    /// <summary>
    /// Creates a limited-range proxy from the current position with a specified length.
    /// </summary>
    /// <param name="baseStream">Stream to wrap.</param>
    /// <param name="length">Length of proxy.</param>
    /// <param name="isolate">If true, enforces stream position for object before reads.</param>
    public LimitedStream(Stream baseStream, long length, bool isolate = true)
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
        _length = length;
        _maxLength = length;
    }

    /// <inheritdoc />
    public override bool CanRead => _baseStream.CanRead;

    /// <inheritdoc />
    public override bool CanSeek => _baseStream.CanSeek;

    /// <inheritdoc />
    public override bool CanWrite => _baseStream.CanWrite;

    /// <inheritdoc />
    public override long Length => _length;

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
                int read = _baseStream.Read(buffer, offset,
                    (int)(Math.Min(_length, _position + count) - _position));
                _position += read;
                return read;
            }
        }
        {
            int read = _baseStream.Read(buffer, offset,
                (int)(Math.Min(_length, _position + count) - _position));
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
                    SeekOrigin.End => _baseStream.Seek(_offset + _length - _baseStream.Length + offset, SeekOrigin.End),
                    _ => throw new ArgumentOutOfRangeException(nameof(origin))
                } - _offset;
            }
        }
        return _position = origin switch
        {
            SeekOrigin.Begin => _baseStream.Seek(_offset + offset, SeekOrigin.Begin),
            SeekOrigin.Current => _baseStream.Seek(offset, SeekOrigin.Current),
            SeekOrigin.End => _baseStream.Seek(_offset + _length - _baseStream.Length + offset, SeekOrigin.End),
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
        if (value > _maxLength)
        {
            throw new ArgumentException(
                $"Cannot set length to {value}, max allowed length {_maxLength} self offset {_offset}");
        }
        if (Isolate)
        {
            lock (_lock)
            {
                if (_baseStream.CanSeek && _offset + value > _baseStream.Length)
                {
                    throw new ArgumentException(
                        $"Cannot set length to {value}, base stream length {_baseStream.Length} self offset {_offset}");
                }
                _length = value;
                _position = Math.Min(_length, _position);
            }
        }
        else
        {
            if (_baseStream.CanSeek && _offset + value > _baseStream.Length)
            {
                throw new ArgumentException(
                    $"Cannot set length to {value}, base stream length {_baseStream.Length} self offset {_offset}");
            }
            _length = value;
            _position = Math.Min(_length, _position);
        }
    }

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count)
    {
        if (Isolate)
        {
            if (_offset + _position != _baseStream.Position)
            {
                _baseStream.Seek(_offset + _position, SeekOrigin.Begin);
            }
            int write = (int)(Math.Min(_length, _position + count) - _position);
            _baseStream.Write(buffer, offset, write);
            _position += write;
        }
        else
        {
            int write = (int)(Math.Min(_length, _position + count) - _position);
            _baseStream.Write(buffer, offset, write);
            _position += write;
        }
    }
}
