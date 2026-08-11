namespace Snare.Proxy.Http;

public enum MalformedReason
{
    InvalidRequestLine, OriginFormNotAllowed, UnsupportedHttpVersion,
    BareLfLineEnding, ObsoleteLineFolding,
    InvalidHeaderName, InvalidHeaderValue, ControlCharacterInHeader,
    RequestLineTooLong, TooManyHeaders, HeaderTooLong, HeadTooLarge,
    InvalidContentLength, MultipleContentLength, ContentLengthAndTransferEncoding,
    ChunkedNotFinalEncoding, InvalidChunkSize, MalformedChunk,
}