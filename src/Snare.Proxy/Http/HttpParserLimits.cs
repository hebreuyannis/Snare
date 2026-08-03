namespace Snare.Proxy.Http;

public sealed record HttpParserLimits
{
    public int MaxRequestLineBytes { get; init; } = 8 * 1024;
    public int MaxHeaderCount      { get; init; } = 100;
    public int MaxHeaderBytes      { get; init; } = 16 * 1024;
    public int MaxHeadBytes        { get; init; } = 64 * 1024;
    public static HttpParserLimits Default { get; } = new();
}