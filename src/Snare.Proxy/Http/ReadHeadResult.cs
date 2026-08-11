namespace Snare.Proxy.Http;

public abstract record ReadHeadResult
{
    public sealed record Parsed(RequestHead Head, ReadOnlyMemory<byte> LeftoverBody) : ReadHeadResult;
    public sealed record Malformed(MalformedReason Reason) : ReadHeadResult;
    public sealed record ConnectionClosed : ReadHeadResult;
}