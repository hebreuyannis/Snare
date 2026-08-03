using System.Text;

namespace Snare.Proxy.Http;

public static class HttpHeadParser
{
    private const byte CR = 0x0D; // '\r'
    private const byte LF = 0x0A; // '\n'
    private const byte SPACE = 0x20;
    private const byte ASTERISK = 0x2A;
    private const byte SLASH = 0x2F;

    private static ReadOnlySpan<byte> SchemeSeparatorSequence => new byte[] { 0x3A, SLASH, SLASH }; // ://
    private static ReadOnlySpan<byte> EndOfHeadersSequence => new byte[] { CR, LF, CR, LF };
    private static ReadOnlySpan<byte> HeaderLineSeparation => new byte[] { CR, LF };

    public static ParseResult<RequestHead> Parse(ReadOnlySpan<byte> buffer, HttpParserLimits limits)
    {
        var indexEndHeader = buffer.IndexOf(EndOfHeadersSequence);
        if(indexEndHeader == -1)
        {
            return new ParseResult<RequestHead>.Incomplete();
        }

        var isBareLFDetected = HasBareLf(buffer[..indexEndHeader]);
        if (isBareLFDetected)
        {
            return new ParseResult<RequestHead>.Malformed(MalformedReason.BareLfLineEnding);
        }

        int indexFirstLine = buffer.IndexOf(HeaderLineSeparation);
        if(indexFirstLine > limits.MaxRequestLineBytes)
        {
            return new ParseResult<RequestHead>.Malformed(MalformedReason.RequestLineTooLong);
        }

        var isParsed = TryParseRequestLine(buffer[..indexFirstLine], out string method, out RequestTarget target, out HttpVersion version, out MalformedReason reason);
        if (!isParsed)
        {
            return new ParseResult<RequestHead>.Malformed(reason);
        }

        var isParse = TryParseHeaders(buffer[(indexFirstLine+2)..indexEndHeader], limits, out var collection, out reason);
        if(!isParse)
            return new ParseResult<RequestHead>.Malformed(reason);
        
        var requestHead = new RequestHead(method, target, version, collection);
        return new ParseResult<RequestHead>.Parsed(requestHead, indexEndHeader + 4);
    }

    private static bool TryParseRequestLine(ReadOnlySpan<byte> line, out string method,
        out RequestTarget target, out HttpVersion version, out MalformedReason reason)
    {
        method = string.Empty;
        version = default;
        reason = default;
        target = new RequestTarget.Asterisk();

        Span<int> positions = stackalloc int[3];
        var nbOccurence = FindOccurence(line, SPACE, positions);
        
        if(nbOccurence != 2)
        {
            reason = MalformedReason.InvalidRequestLine;
            return false;
        }

        var methodByte = line[..positions[0]];
        var targetByte = line[(positions[0]+1)..positions[1]];
        var httpVersionByte = line[(positions[1]+1)..];

        var isMethodValidated = IsValidMethod(methodByte);
        if (!isMethodValidated)
        {
            reason = MalformedReason.InvalidRequestLine;
            return false;
        }

        method = Encoding.ASCII.GetString(methodByte);

        var isVersionValidated = IsHttpVersion(httpVersionByte);
        if (!isVersionValidated)
        {
            reason = MalformedReason.UnsupportedHttpVersion;
            return false;
        }

        version = HttpVersion.Http11;
        
        var isParsed = TryParseTarget(targetByte, method, out target, out var malformedReason);
        if (!isParsed)
        {
            reason = malformedReason;
            return false;
        }

        return true;
    }

    private static int FindOccurence(ReadOnlySpan<byte> data, byte separator, Span<int> destinations)
    {
        int count = 0;
        int offset = 0;

        while (count < destinations.Length)
        {
            int index = data.IndexOf(separator);
            if (index == -1) break;

            destinations[count++] = offset + index;

            int foward = index + 1;
            offset += foward;
            data = data.Slice(foward);
        }

        return count;
    }

    private static bool IsHttpVersion(ReadOnlySpan<byte> httpVersionByte)
    {
        var version = "1.1"u8;
        var protocol = "HTTP/"u8;
        int expectedLength = protocol.Length + version.Length;

        if(expectedLength != httpVersionByte.Length)
        {
            return false;
        }

        return httpVersionByte.StartsWith(protocol) && httpVersionByte[protocol.Length..].SequenceEqual(version);
    }

    private static bool IsValidMethod(ReadOnlySpan<byte> methodByte)
    {
        return methodByte switch
        {
            _ when methodByte.SequenceEqual("GET"u8) => true,
            _ when methodByte.SequenceEqual("POST"u8) => true,
            _ when methodByte.SequenceEqual("OPTIONS"u8) => true,
            _ when methodByte.SequenceEqual("PUT"u8) => true,
            _ when methodByte.SequenceEqual("DELETE"u8) => true,
            _ when methodByte.SequenceEqual("HEAD"u8) => true,
            _ when methodByte.SequenceEqual("PATCH"u8) => true,
            _ when methodByte.SequenceEqual("CONNECT"u8) => true,
            _ when methodByte.SequenceEqual("TRACE"u8) => true,
            _ => false
        };
    }

    private static bool TryParseTarget(ReadOnlySpan<byte> targetBytes, string method,
        out RequestTarget target, out MalformedReason reason)
    {
        reason = default;
        target = new RequestTarget.Asterisk();

        return method is not null && method switch
        {
            _ when targetBytes.IndexOf(SchemeSeparatorSequence) != -1 => TryParseAbsolute(targetBytes, out target, out reason),
            _ when targetBytes.IndexOf(ASTERISK) != -1  => TryParseAsterisk(targetBytes, out target, out reason),
            _ when method.SequenceEqual("CONNECT") => TryParseAuthority(targetBytes, out target, out reason),
            _ when targetBytes.StartsWith(SLASH) => OriginFormNotAllowed(out reason),
            _ => false,
        };
    }

    private static bool TryParseAuthority(ReadOnlySpan<byte> targetBytes, out RequestTarget target, out MalformedReason reason)
    {
        reason = default;
        target = new RequestTarget.Asterisk();
        var hostAndPort = Encoding.ASCII.GetString(targetBytes);

        int portStart = hostAndPort.IndexOf(":");
        if(portStart == -1)
        {
            reason = MalformedReason.InvalidRequestLine;
            return false;
        }

        var host = hostAndPort[..portStart];
        if(host is null || host.Length == 0)
        {
            reason = MalformedReason.InvalidRequestLine;
            return false;
        }

        var port = hostAndPort[(portStart+1)..];
        var isParsed = int.TryParse(port, out int portInt);
        if (!isParsed)
        {
            reason = MalformedReason.InvalidRequestLine;
            return false; 
        }

        target = new RequestTarget.Authority(host, portInt);
        return true; 
    }

    private static bool TryParseAsterisk(ReadOnlySpan<byte> targetBytes, out RequestTarget target, out MalformedReason reason)
    {
        reason = default;
        target = new RequestTarget.Asterisk();
        var hostAndPort = Encoding.ASCII.GetString(targetBytes);
        
        int asteriskIndex = hostAndPort.IndexOf("*");
        if(asteriskIndex == -1 || hostAndPort.Length != 1)
        {
            reason = MalformedReason.InvalidRequestLine;
            return false;  
        }

        return true;
    }

    private static bool TryParseAbsolute(ReadOnlySpan<byte> targetBytes, out RequestTarget target, out MalformedReason reason)
    {
        reason = default;
        target = new RequestTarget.Asterisk();
        var url = Encoding.ASCII.GetString(targetBytes);
        int port = -1;
        ReadOnlySpan<char> rest = url;

        int schemeEnd = rest.IndexOf("://");

        ReadOnlySpan<char> scheme;
        if (schemeEnd != -1)
        {
            scheme = rest[..schemeEnd];
            rest = rest[(schemeEnd + 3)..];
        }
        else
        {
            reason = MalformedReason.InvalidRequestLine;
            return false;
        }

        int pathStart = rest.IndexOf('/');
        ReadOnlySpan<char> hostAndPort;

        ReadOnlySpan<char> pathAndQuery;
        if (pathStart != -1)
        {
            hostAndPort = rest[..pathStart];
            pathAndQuery = rest[pathStart..];
        }
        else
        {
            hostAndPort = rest;
            pathAndQuery = "/";
        }

        int portStart = hostAndPort.IndexOf(':');
        ReadOnlySpan<char> host;
        if (portStart != -1)
        {
            host = hostAndPort[..portStart];
            ReadOnlySpan<char> portSpan = hostAndPort[(portStart + 1)..];

            if (int.TryParse(portSpan, out int parsedPort))
            {
                port = parsedPort;
            }
            else
            {
                reason = MalformedReason.InvalidRequestLine;
                return false;
            }
        }
        else
        {
            host = hostAndPort;
            if (scheme.Equals("http", StringComparison.OrdinalIgnoreCase))
                port = 80;
            else if (scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
                port = 443;
            else { reason = MalformedReason.InvalidRequestLine; return false; }
        }

        if (host.IsEmpty)
        {
            return false;
        }

        target = new RequestTarget.Absolute(scheme.ToString(), host.ToString(), port, pathAndQuery.ToString());
        return true;
    }

    private static bool OriginFormNotAllowed(out MalformedReason reason)
    {
        reason = MalformedReason.OriginFormNotAllowed;
        return false;
    }
    
    private static bool HasBareLf(ReadOnlySpan<byte> head)
    {
       for(int indexLF = 0; indexLF < head.Length; indexLF++)
        {
            if(head[indexLF] == LF && (indexLF == 0 || head[indexLF - 1] != CR))
            {
                return true;
            }
        }
        return false;
    }

    private static bool TryParseHeaders(ReadOnlySpan<byte> headersBlock, HttpParserLimits limits,
        out HeaderCollection headers, out MalformedReason reason)
    {
        reason = default;
        headers = new HeaderCollection([]);
        int nbHeaderRow = 0;
        ReadOnlySpan<byte> rest = headersBlock;
        var headerFields = new List<HeaderField>();

        while(rest.Length > 0)
        {
            var index = rest.IndexOf(HeaderLineSeparation);
            ReadOnlySpan<byte> line;
            if(index != -1)
            {
                line = rest[..index];
                rest = rest[(index+2)..];
                
            } else
            {
                line = rest;
                rest = [];
            }
            
            if(line.Length > limits.MaxHeaderBytes)
            {
                reason = MalformedReason.HeaderTooLong;
                return false;
            }

            var isHeaderParsed = TryParseHeaderRow(line, out var header);
            if (!isHeaderParsed)
            {
                reason = MalformedReason.InvalidHeaderName;
                return false;
            }

            headerFields.Add(header);

            nbHeaderRow++;
            if(nbHeaderRow > limits.MaxHeaderCount)
            {
                reason = MalformedReason.TooManyHeaders;
                return false;
            }
        }

        headers = new HeaderCollection(headerFields);

        return true;
    }

    private static bool TryParseHeaderRow(ReadOnlySpan<byte> value, out HeaderField headerField)
    {
        headerField = new HeaderField(string.Empty, string.Empty);
        var rawValue = Encoding.ASCII.GetString(value);
        var index = rawValue.IndexOf(':');
        if(index == -1)
            return false;

        string headerName = rawValue[..index].Trim();
        if(headerName.Length == 0)
            return false;

        headerField = new HeaderField(headerName, rawValue[(index+1)..].Trim());

        return true;
    }
}