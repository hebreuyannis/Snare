using System.Buffers;
using Snare.Proxy.Http;

namespace Snare.Proxy.Streams;

public sealed class ChunkedBodyStream : Stream
{
    private ChunkedDecoder _chunkedDecoder;
    private const int BUFFER_SIZE = 4096;
    private ArrayBufferWriter<byte> _pending = new ArrayBufferWriter<byte>();
    private Stream _source;
    private bool _completed;
    private byte[] _undelivered = [];
    private int _undeliveredPos;


    public ChunkedBodyStream(ReadOnlyMemory<byte> leftOver, Stream source)
    {
        this._pending.Write(leftOver.Span);
        this._source = source;
        this._chunkedDecoder = new ChunkedDecoder();
    }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotImplementedException();

    public override long Position { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        while (true)
        {
            int consumed;

            if (_undeliveredPos < _undelivered.Length)
            {
                int available = _undelivered.Length - _undeliveredPos;
                int toCopy = Math.Min(count, available);
                _undelivered.AsSpan(_undeliveredPos, toCopy).CopyTo(buffer.AsSpan(offset));
                _undeliveredPos += toCopy;
                return toCopy;
            }

            if (_completed) return 0;

            var output = new ArrayBufferWriter<byte>();
            var status = _chunkedDecoder.Decode(_pending.WrittenSpan, output, out consumed, out MalformedReason reason);
            var remaining = _pending.WrittenSpan[consumed..].ToArray();
            _pending.Clear();
            _pending.Write(remaining);

            if (status == ChunkDecodeStatus.Malformed)
                throw new IOException("malformed chunked body");

            if (status == ChunkDecodeStatus.Completed || output.WrittenCount > 0)
            {
                var decoded = output.WrittenSpan;
                int toCopy = Math.Min(count, decoded.Length);
                decoded.Slice(0, toCopy).CopyTo(buffer.AsSpan(offset));
                
                if (decoded.Length > toCopy)
                {
                    _undelivered = decoded[toCopy..].ToArray(); 
                    _undeliveredPos = 0;
                }
                if (status == ChunkDecodeStatus.Completed)
                    _completed = true;
                
                return toCopy;
            }

            var localBuffer = new byte[BUFFER_SIZE];
            int numRead = _source.Read(localBuffer, 0, BUFFER_SIZE);
            if (numRead == 0)
                throw new IOException("unexpected end of stream: body truncated");

            _pending.Write(localBuffer.AsSpan(0, numRead));
        }
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotImplementedException();
    }

    public override void SetLength(long value)
    {
        throw new NotImplementedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotImplementedException();
    }
}