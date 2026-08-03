namespace Snare.Proxy.Http;

public abstract record BodyFraming
{
    public sealed record None : BodyFraming;
    public sealed record FixedLength(long Length) : BodyFraming;
    public sealed record Chunked : BodyFraming;
    public sealed record UntilConnectionClose : BodyFraming;  
}

public abstract record FramingResult
{
    public sealed record Resolved(BodyFraming Framing) : FramingResult;
    public sealed record Malformed(MalformedReason Reason, string? Detail = null) : FramingResult;
}