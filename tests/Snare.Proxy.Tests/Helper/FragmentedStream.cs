namespace Snare.Proxy.Tests.Helper;


public sealed class FragmentedStream : Stream
{
    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => this._data.Length;

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    private readonly byte[] _data;
    private readonly int _chunkSize;
    private int _position;

    public FragmentedStream(byte[] data, int chunkSize = 1)
    {
        _data = data;
        _chunkSize = chunkSize;
    }

     public override int Read(byte[] buffer, int offset, int count)
    {
        if (_position >= _data.Length)
            return 0;   // fin de flux

        int toCopy = Math.Min(Math.Min(count, _chunkSize), _data.Length - _position);
        Array.Copy(_data, _position, buffer, offset, toCopy);
        _position += toCopy;
        return toCopy;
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

    public override void Flush()
    {
    }
}