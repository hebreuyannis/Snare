namespace Snare.Proxy.Http;

public abstract record ParseResult<T>
{
    public sealed record Parsed(T Value, int ConsumedBytes) : ParseResult<T>;
    public sealed record Incomplete : ParseResult<T>;
    public sealed record Malformed(MalformedReason Reason, string? Detail = null) : ParseResult<T>;
}