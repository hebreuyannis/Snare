using System.Text;
using Snare.Proxy.Http;
using Snare.Proxy.Tests.Helper;

namespace Snare.Proxy.Tests;

public class HttpRequestReaderTests
{
    [Fact]
    public async Task ReadHeadAsync_CompleteHeadInOneRead_ReturnsParsed()
    {
        // Arrange
        var rawInput = "GET http://ex.com/ HTTP/1.1\r\nHost: ex.com\r\n\r\n";
        var bytesInput = Encoding.ASCII.GetBytes(rawInput);
        var stream = new MemoryStream(bytesInput);
        var limits = HttpParserLimits.Default;
        var reader = new HttpRequestReader(stream, limits);
        var ct = CancellationToken.None;
        
        // Test
        var result = await reader.ReadHeadAsync(ct);

        // Assert
        var parsedResult = Assert.IsType<ReadHeadResult.Parsed>(result);
        Assert.Equal("GET", parsedResult.Head.Method);
        Assert.Equal("ex.com", parsedResult.Head.Headers.GetValues("Host")[0]);
        var target = Assert.IsType<RequestTarget.Absolute>(parsedResult.Head.Target);
        Assert.Equal("ex.com", target.Host);
        Assert.Equal(80, target.Port);
        Assert.Equal(0, parsedResult.LeftoverBody.Length);
    }


    [Fact]
    public async Task ReadHeadAsync_HeadSplitAcrossReads_AccumulatesAndParses()
    {
        // Arrange
        var rawInput = "GET http://ex.com/ HTTP/1.1\r\nHost: ex.com\r\n\r\n";
        var stream = new FragmentedStream(Encoding.ASCII.GetBytes(rawInput), chunkSize: 1);  
        var reader = new HttpRequestReader(stream, HttpParserLimits.Default);
        var ct = CancellationToken.None;
        
        // Test
        var result = await reader.ReadHeadAsync(ct);

        // Assert
        var parsedResult = Assert.IsType<ReadHeadResult.Parsed>(result);
        Assert.Equal("GET", parsedResult.Head.Method);
        Assert.Equal("ex.com", parsedResult.Head.Headers.GetValues("Host")[0]);
        var target = Assert.IsType<RequestTarget.Absolute>(parsedResult.Head.Target);
        Assert.Equal("ex.com", target.Host);
        Assert.Equal(80, target.Port);
        Assert.Equal(0, parsedResult.LeftoverBody.Length);
    }

    [Fact]
    public async Task ReadHeadAsync_HeadPlusBodyStartInOneRead_PreservesBodyBytes()
    {
        // Arrange
        var rawInput = "GET http://ex.com/ HTTP/1.1\r\nHost: ex.com\r\nTransfer-Encoding: chunked\r\n\r\n5\r\nHello\r\n6\r\n World\r\n0\r\n\r\n";
        var stream = new MemoryStream(Encoding.ASCII.GetBytes(rawInput));  
        var reader = new HttpRequestReader(stream, HttpParserLimits.Default);
        var ct = CancellationToken.None;
        
        // Test
        var result = await reader.ReadHeadAsync(ct);

        // Assert
        var parsedResult = Assert.IsType<ReadHeadResult.Parsed>(result);
        Assert.Equal("GET", parsedResult.Head.Method);
        Assert.Equal("ex.com", parsedResult.Head.Headers.GetValues("Host")[0]);
        var target = Assert.IsType<RequestTarget.Absolute>(parsedResult.Head.Target);
        Assert.Equal("ex.com", target.Host);
        Assert.Equal(80, target.Port);
        Assert.Equal(26, parsedResult.LeftoverBody.Length);
        Assert.Equal("5\r\nHello\r\n6\r\n World\r\n0\r\n\r\n", Encoding.ASCII.GetString(parsedResult.LeftoverBody.Span));
    }

    [Fact]
    public async Task ReadHeadAsync_StreamClosedImmediately_ReturnsConnectionClosed()
    {
        // Arrange
        var stream = new MemoryStream([]);
        var limits = HttpParserLimits.Default;
        var reader = new HttpRequestReader(stream, limits);
        var ct = CancellationToken.None;
        
        // Test
        var result = await reader.ReadHeadAsync(ct);

        // Assert
        Assert.IsType<ReadHeadResult.ConnectionClosed>(result);
    }

    [Fact]
    public async Task ReadHeadAsync_StreamClosesMidHead_ReturnsConnectionClosed()
    {
        // Arrange
        var rawInput = "GET http://ex";
        var bytesInput = Encoding.ASCII.GetBytes(rawInput);
        var stream = new MemoryStream(bytesInput);
        var limits = HttpParserLimits.Default;
        var reader = new HttpRequestReader(stream, limits);
        var ct = CancellationToken.None;
        
        // Test
        var result = await reader.ReadHeadAsync(ct);

        // Assert
        Assert.IsType<ReadHeadResult.ConnectionClosed>(result);
    }

    [Fact]
    public async Task ReadHeadAsync_MalformedHead_ReturnsMalformed()
    {
        // Arrange
        var rawInput = "GET http://ex.com/ HTTP/1.1\nHost: ex.com\r\n\r\n";
        var bytesInput = Encoding.ASCII.GetBytes(rawInput);
        var stream = new MemoryStream(bytesInput);
        var limits = HttpParserLimits.Default;
        var reader = new HttpRequestReader(stream, limits);
        var ct = CancellationToken.None;
        
        // Test
        var result = await reader.ReadHeadAsync(ct);

        // Assert
        var malformed = Assert.IsType<ReadHeadResult.Malformed>(result);
        Assert.Equal(MalformedReason.BareLfLineEnding, malformed.Reason);
    }
}