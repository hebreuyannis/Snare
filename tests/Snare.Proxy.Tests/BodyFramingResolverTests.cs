using Snare.Proxy.Http;

namespace Snare.Proxy.Tests;

public class BodyFramingResolverTests
{
    [Fact]
    public void Resolve_NoBodyHeaders_ReturnsNoBody()
    {
        // ARRANGE
        var headers = new HeaderCollection([]);

        // TEST
        var result = BodyFramingResolver.Resolve(headers);

        // ASSERT
        var resolved = Assert.IsType<FramingResult.Resolved>(result);
        Assert.IsType<BodyFraming.None>(resolved.Framing);
    }

    [Fact]
    public void Resolve_ContentLengthZero_ReturnsNoBody()
    {
        // ARRANGE
        var headers = new HeaderCollection([new HeaderField("Content-Length", "0")]);

        // TEST
        var result = BodyFramingResolver.Resolve(headers);

        // ASSERT
        var resolved = Assert.IsType<FramingResult.Resolved>(result);
        Assert.IsType<BodyFraming.None>(resolved.Framing);
    }

    [Fact]
    public void Resolve_ValidContentLength_ReturnsFixedLength()
    {
        // ARRANGE
        var headers = new HeaderCollection([new HeaderField("Content-Length", "15")]);

        // TEST
        var result = BodyFramingResolver.Resolve(headers);

        // ASSERT
        var resolved = Assert.IsType<FramingResult.Resolved>(result);
        var fixedLength = Assert.IsType<BodyFraming.FixedLength>(resolved.Framing);
        Assert.Equal(15, fixedLength.Length);
    }

    [Fact]
    public void Resolve_ContentLengthNonNumeric_Rejects()
    {
        // ARRANGE
        var headers = new HeaderCollection([new HeaderField("Content-Length", "1x5")]);

        // TEST
        var result = BodyFramingResolver.Resolve(headers);

        // ASSERT
        var malformed = Assert.IsType<FramingResult.Malformed>(result);
        Assert.Equal(MalformedReason.InvalidContentLength, malformed.Reason);
    }

    [Theory]
    [InlineData("-15")]
    [InlineData("+15")]
    [InlineData("")]
    public void Resolve_NegativeOrSignedContentLength_Rejects(string contentLengthValue)
    {
        // ARRANGE
        var headers = new HeaderCollection([new HeaderField("Content-Length", contentLengthValue)]);
        
        // TEST
        var result = BodyFramingResolver.Resolve(headers);
        
        // ASSERT
        var malformed = Assert.IsType<FramingResult.Malformed>(result);
        Assert.Equal(MalformedReason.InvalidContentLength, malformed.Reason);
    }

    [Fact]
    public void Resolve_MultipleContentLengthsDiffering_Rejects()
    {
        // ARRANGE
        var headers = new HeaderCollection([new HeaderField("Content-Length", "15"), new HeaderField("Content-Length", "25")]);

        // TEST
        var result = BodyFramingResolver.Resolve(headers);

        // ASSERT
        var malformed = Assert.IsType<FramingResult.Malformed>(result);
        Assert.Equal(MalformedReason.MultipleContentLength, malformed.Reason);
    }

    [Fact]
    public void Resolve_TransferEncodingChunked_ReturnsChunked()
    {
        // ARRANGE
        var headers = new HeaderCollection([new HeaderField("Transfer-Encoding", "chunked")]);

        // TEST
        var result = BodyFramingResolver.Resolve(headers);

        // ASSERT
        var resolved = Assert.IsType<FramingResult.Resolved>(result);
        Assert.IsType<BodyFraming.Chunked>(resolved.Framing);
    }

    [Fact]
    public void Resolve_ChunkedNotFinalEncoding_Rejects()
    {
        // ARRANGE
        var headers = new HeaderCollection([new HeaderField("Transfer-Encoding", "chunked, gzip")]);
        
        // TEST
        var result = BodyFramingResolver.Resolve(headers);
        
        // ASSERT
        var malformed = Assert.IsType<FramingResult.Malformed>(result);
        Assert.Equal(MalformedReason.ChunkedNotFinalEncoding, malformed.Reason);
    }

    [Fact]
    public void Resolve_ContentLengthAndTransferEncoding_Rejects()
    {
        // ARRANGE
        var headers = new HeaderCollection([new HeaderField("Content-Length", "15"), new HeaderField("Transfer-Encoding", "chunked")]);

        // TEST
        var result = BodyFramingResolver.Resolve(headers);

        // ASSERT
        var malformed = Assert.IsType<FramingResult.Malformed>(result);
        Assert.Equal(MalformedReason.ContentLengthAndTransferEncoding, malformed.Reason);
    }
}