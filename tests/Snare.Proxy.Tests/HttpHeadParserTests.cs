using System.Text;
using Snare.Proxy.Http;

namespace Snare.Proxy.Tests;


public class HttpHeadParserTests
{
    [Fact]
    public void Parse_MinimalGetRequest_ReturnsMethodTargetVersion()
    {
        // Arrange
        var limits = HttpParserLimits.Default;
        string rawRequest = "GET http://ex.com/ HTTP/1.1\r\nHost: ex.com\r\n\r\n";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        var parsed = Assert.IsType<ParseResult<RequestHead>.Parsed>(result).Value;
        Assert.Equal("GET", parsed.Method);
        Assert.Equal(HttpVersion.Http11, parsed.Version);

        var target = Assert.IsType<RequestTarget.Absolute>(parsed.Target);
        Assert.Equal("ex.com", target.Host);
    }

    [Fact]
    public void Parse_AbsoluteFormTarget_ExtractsSchemeHostPortPath()
    {
        // Arrange
        var limits = HttpParserLimits.Default;
        string rawRequest = "GET http://ex.com/path HTTP/1.1\r\nHost: ex.com:8080\r\n\r\n";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        var parsed = Assert.IsType<ParseResult<RequestHead>.Parsed>(result).Value;
        Assert.Equal("GET", parsed.Method);
        Assert.Equal(HttpVersion.Http11, parsed.Version);

        var target = Assert.IsType<RequestTarget.Absolute>(parsed.Target);
        Assert.Equal("ex.com", target.Host);
        Assert.Equal(80, target.Port);
        Assert.Equal("/path", target.PathAndQuery);
    }

    [Fact]
    public void Parse_AbsoluteFormWithoutExplicitPort_DefaultsPortFromScheme()
    {
        // Arrange
        var limits = HttpParserLimits.Default;
        string rawRequest = "GET http://ex.com/ HTTP/1.1\r\nHost: ex.com\r\n\r\n";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        var parsed = Assert.IsType<ParseResult<RequestHead>.Parsed>(result).Value;
        Assert.Equal("GET", parsed.Method);
        Assert.Equal(HttpVersion.Http11, parsed.Version);

        var target = Assert.IsType<RequestTarget.Absolute>(parsed.Target);
        Assert.Equal("ex.com", target.Host);
        Assert.Equal(80, target.Port);
    }

    [Fact]
    public void Parse_AbsoluteFormWithQueryString_PreservesQuery()
    {
        // Arrange
        var limits = HttpParserLimits.Default;
        string rawRequest = "GET http://ex.com/path?query=azerty HTTP/1.1\r\nHost: ex.com\r\n\r\n";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        var parsed = Assert.IsType<ParseResult<RequestHead>.Parsed>(result).Value;
        Assert.Equal("GET", parsed.Method);
        Assert.Equal(HttpVersion.Http11, parsed.Version);

        var target = Assert.IsType<RequestTarget.Absolute>(parsed.Target);
        Assert.Equal("ex.com", target.Host);
        Assert.Equal(80, target.Port);
        Assert.Equal("/path?query=azerty", target.PathAndQuery);
    }

    [Fact]
    public void Parse_ConnectRequest_RecognizedAsAuthorityForm()
    {
        // Arrange
        var limits = HttpParserLimits.Default;
        string rawRequest = "CONNECT ex.com:443 HTTP/1.1\r\nHost: ex.com:443\r\n\r\n";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        var parsed = Assert.IsType<ParseResult<RequestHead>.Parsed>(result).Value;
        Assert.Equal("CONNECT", parsed.Method);
        Assert.Equal(HttpVersion.Http11, parsed.Version);

        var target = Assert.IsType<RequestTarget.Authority>(parsed.Target);
        Assert.Equal("ex.com", target.Host);
        Assert.Equal(443, target.Port);
    }

    [Fact]
    public void Parse_OptionsAsterisk_DoesNotThrow()
    {
        // Arrange
        var limits = HttpParserLimits.Default;
        string rawRequest = "OPTIONS * HTTP/1.1\r\nHost: ex.com\r\n\r\n";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        var parsed = Assert.IsType<ParseResult<RequestHead>.Parsed>(result).Value;
        Assert.Equal("OPTIONS", parsed.Method);

        Assert.IsType<RequestTarget.Asterisk>(parsed.Target);
    }

    [Fact]
    public void Parse_OriginFormTarget_RejectsForExplicitProxy()
    {
        // Arrange
        var limits = HttpParserLimits.Default;
        string rawRequest = "GET /index.html HTTP/1.1\r\nHost: ex.com\r\n\r\n";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        var malformed = Assert.IsType<ParseResult<RequestHead>.Malformed>(result);
        Assert.Equal(MalformedReason.OriginFormNotAllowed, malformed.Reason);
    }

    [Fact]
    public void Parse_UnknownHttpVersion_Rejects()
    {
        // Arrange
        var limits = HttpParserLimits.Default;
        string rawRequest = "GET http://ex.com/ HTTP/0.1\r\nHost: ex.com\r\n\r\n";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        var malformed = Assert.IsType<ParseResult<RequestHead>.Malformed>(result);
        Assert.Equal(MalformedReason.UnsupportedHttpVersion, malformed.Reason);
    }

    [Theory]
    [InlineData("\nGET http://ex.com/ HTTP/1.1\r\nHost: ex.com\r\n\r\n")]
    [InlineData("GET http://ex.com/ HTTP/1.1\r\nHost: ex.com\nAccept: */*\r\n\r\n")]
    [InlineData("GET http://ex.com/ HTTP/1.1\n\rHost: ex.com\r\n\r\n")]
    [InlineData("GET http://ex.com/ HTTP/1.1\r\nHost: ex.com\r\nX:\ny\r\n\r\n")]
    public void Parse_BareLfLineEnding_RejectsAsMalformed(string rawRequest)
    {
        // Arrange
        var limits = HttpParserLimits.Default;
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        var malformed = Assert.IsType<ParseResult<RequestHead>.Malformed>(result);
        Assert.Equal(MalformedReason.BareLfLineEnding, malformed.Reason);
    }

    [Fact]
    public void Parse_MissingFinalCrlf_ReturnsIncomplete()
    {
        // Arrange
        var limits = HttpParserLimits.Default;
        string rawRequest = "GET http://ex.com/ HTTP/1.1\r\nHost: ex.com";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        Assert.IsType<ParseResult<RequestHead>.Incomplete>(result);
    }

    [Fact]
    public void Parse_TruncatedMidHead_ReturnsIncomplete()
    {
        // Arrange
        var limits = HttpParserLimits.Default;
        string rawRequest = "GET http://ex.";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        Assert.IsType<ParseResult<RequestHead>.Incomplete>(result);
    }

    [Fact]
    public void Parse_EmptyInput_ReturnsIncomplete()
    {
        // Arrange
        var limits = HttpParserLimits.Default;
        string rawRequest = "";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        Assert.IsType<ParseResult<RequestHead>.Incomplete>(result);
    }

    [Fact]
    public void Parse_RequestLineExceedingLimit_Rejects()
    {
        // Arrange
        var limits = HttpParserLimits.Default with { MaxRequestLineBytes = 20 };
        string rawRequest = "GET http://someveryveryveyrlongurl.com/ HTTP/1.1\r\nHost: someveryveryveyrlongurl.com\r\n\r\n";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        var malformed = Assert.IsType<ParseResult<RequestHead>.Malformed>(result);
        Assert.Equal(MalformedReason.RequestLineTooLong, malformed.Reason);
    }

    [Fact]
    public void Parse_TooManyHeaders_Rejects()
    {
        // Arrange
        var limits = HttpParserLimits.Default with { MaxHeaderCount = 2 };
        string rawRequest = "GET http://ex.com/ HTTP/1.1\r\nHost: ex.com\r\nUser-Agent: Mozilla/5.0 (Windows NT 10.0; Win64; x64)\r\nAccept: text/html,application/xhtml+xml\r\n\r\n";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        var malformed = Assert.IsType<ParseResult<RequestHead>.Malformed>(result);
        Assert.Equal(MalformedReason.TooManyHeaders, malformed.Reason);
    }

    [Fact]
    public void Parse_SingleHeaderExceedingLimit_Rejects()
    {
        // Arrange
        var limits = HttpParserLimits.Default with { MaxHeaderBytes = 20 };
        string rawRequest = "GET http://someurl.com/ HTTP/1.1\r\nHost: someveryveryveyrlongurl.com\r\n\r\n";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        var malformed = Assert.IsType<ParseResult<RequestHead>.Malformed>(result);
        Assert.Equal(MalformedReason.HeaderTooLong, malformed.Reason);
    }

    [Fact]
    public void Parse_EmptyHeaderName_Rejects()
    {
        // ARRANGE
        var limits = HttpParserLimits.Default;
        var rawRequest = "GET http://ex.com/ HTTP/1.1\r\n: ex.com\r\n\r\n";
        var buffer = Encoding.ASCII.GetBytes(rawRequest);

        // TEST
        var result = HttpHeadParser.Parse(buffer, limits);

        // ASSERT
        var malformed = Assert.IsType<ParseResult<RequestHead>.Malformed>(result);
        Assert.Equal(MalformedReason.InvalidHeaderName, malformed.Reason);
    }
}