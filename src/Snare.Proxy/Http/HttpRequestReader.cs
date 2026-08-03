namespace Snare.Proxy.Http;

public sealed class HttpRequestReader
{
    public HttpRequestReader(Stream stream, HttpParserLimits limits)
    {
        throw new NotImplementedException();
    }
    public ValueTask<ParseResult<RequestHead>> ReadHeadAsync(CancellationToken ct)
    {
        throw new NotImplementedException();
    }
    public Stream CreateBodyStream(BodyFraming framing)  {
        throw new NotImplementedException();
    } // rend un Stream borné/dé-chunké, EOF en fin de body
}