namespace Snare.Proxy.Streams;

public sealed class FixedLengthBodyStream : Stream
{
    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotImplementedException();

    public override long Position { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

    private ReadOnlyMemory<byte> _leftOver;
    private Stream _source;
    private long _fixedLength;
    private int _delivered;              
    private int _leftoverPos;           

    public FixedLengthBodyStream(ReadOnlyMemory<byte> leftOver, Stream source, long fixedLength)
    {
        _leftOver = leftOver;
        _source = source;
        _fixedLength = fixedLength;
    }

    public override void Flush()
    {
        throw new NotImplementedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (_delivered >= _fixedLength)
            return 0;                    

        int maxThisCall = (int)Math.Min(count, _fixedLength - _delivered);

        // Source 1 
        int leftoverRemaining = _leftOver.Length - _leftoverPos;
        if (leftoverRemaining > 0)
        {
            int toCopy = Math.Min(maxThisCall, leftoverRemaining);
            _leftOver.Span.Slice(_leftoverPos, toCopy).CopyTo(buffer.AsSpan(offset));
            _leftoverPos += toCopy;
            _delivered += toCopy;
            return toCopy;              
        }

        // Source 2 
        int read = _source.Read(buffer, offset, maxThisCall);
        if (read == 0)                   
            throw new IOException("unexpected end of stream: body truncated");
        _delivered += read;
        return read;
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