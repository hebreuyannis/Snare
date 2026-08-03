namespace Snare.Proxy.Http;

public sealed record RequestHead(
    string Method,
    RequestTarget Target,
    HttpVersion Version,
    HeaderCollection Headers);

public abstract record RequestTarget
{
    public sealed record Absolute(string Scheme, string Host, int Port, string PathAndQuery) : RequestTarget;
    public sealed record Authority(string Host, int Port) : RequestTarget;   // CONNECT
    public sealed record Asterisk : RequestTarget;                            // OPTIONS *
}

public enum HttpVersion { Http11 } 