using System.Buffers;
using Snare.Proxy.Streams;

namespace Snare.Proxy.Http;

public sealed class HttpRequestReader
{
    private readonly Stream _source;
    private readonly HttpParserLimits _limits;

    public HttpRequestReader(Stream stream, HttpParserLimits limits)
    {
        this._source = stream;
        this._limits = limits;
    }

    public async ValueTask<ReadHeadResult> ReadHeadAsync(CancellationToken ct)
    {
        var accumulatedBuffer = new ArrayBufferWriter<byte>();
        int readingSize = 1024*4;
        var readingBuffer = new byte[readingSize];
        
        while (true)
        {
            ct.ThrowIfCancellationRequested();

            var nbByteRead = await _source.ReadAsync(readingBuffer, ct);
            if(nbByteRead == 0)
            {
                return new ReadHeadResult.ConnectionClosed();
            }

            accumulatedBuffer.Write(readingBuffer[..nbByteRead]);
            if(accumulatedBuffer.WrittenCount > _limits.MaxHeadBytes)
            {
                return new ReadHeadResult.Malformed(MalformedReason.HeadTooLarge);
            }

            var parsedResult = HttpHeadParser.Parse(accumulatedBuffer.WrittenSpan, _limits);
            if(parsedResult is ParseResult<RequestHead>.Incomplete)
                continue;

            if(parsedResult is ParseResult<RequestHead>.Malformed malformed)
                return new ReadHeadResult.Malformed(malformed.Reason);

            if(parsedResult is ParseResult<RequestHead>.Parsed parsed)
            {
                // remove the pointer and create an object on the heap
                var leftover = accumulatedBuffer.WrittenSpan[parsed.ConsumedBytes..].ToArray();
                return new ReadHeadResult.Parsed(parsed.Value, leftover);
            }

            throw new InvalidOperationException("unreachable");
        }
    }

    public Stream CreateBodyStream(BodyFraming framing, ReadOnlyMemory<byte> leftOver) => framing switch
    {
        BodyFraming.None => Stream.Null,
        BodyFraming.FixedLength f => new FixedLengthBodyStream(leftOver, _source, f.Length),
        BodyFraming.Chunked => new ChunkedBodyStream(leftOver, _source),
        _ => throw new ArgumentOutOfRangeException(nameof(framing))
    };
}