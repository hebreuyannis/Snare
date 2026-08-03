namespace Snare.Proxy.Http;

public static class BodyFramingResolver
{
    private const string ContentLengthHeader = "Content-Length";
    private const string TransferEncodingHeader = "Transfer-Encoding";
    private const string Chunked = "chunked";

    public static FramingResult Resolve(HeaderCollection headers)
    {
        var hasContentLength = headers.Contains(ContentLengthHeader);
        var hasTransferEncoding = headers.Contains(TransferEncodingHeader);

        if(hasContentLength && hasTransferEncoding)
        {
            return new FramingResult.Malformed(MalformedReason.ContentLengthAndTransferEncoding);
        }

        if(!hasContentLength && !hasTransferEncoding)
        {
            return new FramingResult.Resolved(new BodyFraming.None());
        }

        if (hasContentLength)
        {
            var contentValues = headers.GetValues(ContentLengthHeader);
            var isSignedOrBlank = HasBlankOrSignedContentLength(contentValues);
            if (isSignedOrBlank)
            {
                return new FramingResult.Malformed(MalformedReason.InvalidContentLength);
            }

            var hasDifferentContentLenght = HasMultipleContentLength(contentValues);
            if (hasDifferentContentLenght)
            {
                return new FramingResult.Malformed(MalformedReason.MultipleContentLength);
            }

            var contentLengthValue = contentValues[0];
            var isParsed = long.TryParse(contentLengthValue, out long contentLength);
            if (!isParsed)
            {
                return new FramingResult.Malformed(MalformedReason.InvalidContentLength);                
            }

            if(contentLength == 0)
            {
                return new FramingResult.Resolved(new BodyFraming.None());
            }

            return new FramingResult.Resolved(new BodyFraming.FixedLength(contentLength)); 
        }   

        var transferValues = headers.GetValues(TransferEncodingHeader);
        var lastEncoding = transferValues[0].Split(',').Last().Trim();
        if (lastEncoding.Equals(Chunked, StringComparison.OrdinalIgnoreCase))
            return new FramingResult.Resolved(new BodyFraming.Chunked());
        return new FramingResult.Malformed(MalformedReason.ChunkedNotFinalEncoding);
    }

    private static bool HasBlankOrSignedContentLength(IReadOnlyList<string> values)
    {

        foreach(string value in values)
        {
            var isDigits = IsAllDigits(value);
            if (!isDigits)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAllDigits(string value)
    {
        foreach (char item in value)
        {
            if(!char.IsAsciiDigit(item))
                return false;
        }

        return true;
    }

    private static bool HasMultipleContentLength(IReadOnlyList<string> values)
    {
        var refValue = values[0];
        foreach(string value in values)
        {
            if(value != refValue)
                return true;
        }

        return false;
    }

    private static bool HasChunked(string headerValue)
    {
        return headerValue.IndexOf(Chunked, StringComparison.OrdinalIgnoreCase) != -1;
    }

    private static bool IsChunkLocatedAtEnd(string value)
    {
        return value.Split(',').Last().Trim().Equals(Chunked);
    }
}