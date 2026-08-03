using System.Buffers;
using System.Diagnostics;
using System.Globalization;

namespace Snare.Proxy.Http;

public enum ChunkDecodeStatus { NeedMoreData, Produced, Completed, Malformed }

public sealed class ChunkedDecoder
{
    private const byte CR = 0x0D; // '\r'
    private const byte LF = 0x0A; // '\n'
    private const byte SEMICOLON = 0x3B; // ;
    private static ReadOnlySpan<byte> Separator => new byte[] { CR, LF };

    private enum State { ReadingSize, ReadingData, ReadingTrailer, Done }
    private State _state = State.ReadingSize;  
    private int _remaining = 0;
    
    public ChunkDecodeStatus Decode(
        ReadOnlySpan<byte> input,
        IBufferWriter<byte> output,
        out int consumed,
        out MalformedReason reason)
    {
        consumed = 0;
        reason = default;
        int offset = 0;   

        while (true)
        {
            ChunkDecodeStatus status = _state switch
            {
                State.ReadingSize    => HandleReadingSize(input, ref offset, out reason),
                State.ReadingData    => HandleReadingData(input, ref offset, output),
                State.ReadingTrailer => HandleTrailer(input, ref offset, out reason),
                State.Done           => HandleDone(input, ref offset, out reason),
                _ => throw new InvalidOperationException()
            };

            if (status == ChunkDecodeStatus.NeedMoreData
                || status == ChunkDecodeStatus.Completed
                || status == ChunkDecodeStatus.Malformed)
            {
                consumed = offset;
                return status;
            }
        }
    }

    private ChunkDecodeStatus HandleReadingSize(ReadOnlySpan<byte> input, ref int offset, out MalformedReason reason)
    {
        reason = default;
        var rest = input[offset..]; 
        var separatorIndex = rest.IndexOf(Separator);
        if(separatorIndex == -1)
            return ChunkDecodeStatus.NeedMoreData;

        var workingInput = rest[..separatorIndex];
        var semicolonIndex = workingInput.IndexOf(SEMICOLON);
        var hasSemicolon = semicolonIndex != -1;
        if (hasSemicolon)
        {
            workingInput = workingInput[..semicolonIndex];
        }

        var isParsed = int.TryParse(workingInput, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _remaining);
        if (!isParsed)
        {
            reason = MalformedReason.InvalidChunkSize;
            return ChunkDecodeStatus.Malformed;
        }

        offset += separatorIndex + 2;
        if (_remaining == 0)
        {
            _state = State.Done;
            return ChunkDecodeStatus.Produced; 
        }

        _state = State.ReadingData;
        return ChunkDecodeStatus.Produced;
    }

    private ChunkDecodeStatus HandleReadingData(ReadOnlySpan<byte> input, ref int offset, IBufferWriter<byte> output)
    {
        var rest = input[offset..];
        if(rest.Length < _remaining)
        {
            output.Write(rest);
            offset += rest.Length;
            _remaining -= rest.Length;
            return ChunkDecodeStatus.NeedMoreData;
        }

        output.Write(rest[.._remaining]);
        offset += _remaining;
        _remaining = 0;
        _state = State.ReadingTrailer;
        return ChunkDecodeStatus.Produced;
    }

    private ChunkDecodeStatus HandleTrailer(ReadOnlySpan<byte> input, ref int offset, out MalformedReason reason)
    {
        reason = default;
        var rest = input[offset..];
        if(rest.Length < 2)
            return ChunkDecodeStatus.NeedMoreData;

        if (rest[..2].SequenceEqual(Separator))
        {
            _state = State.ReadingSize;
            offset += 2;
            return ChunkDecodeStatus.Produced;
        }

        reason = MalformedReason.MalformedChunk;
        return ChunkDecodeStatus.Malformed;
    }

    private ChunkDecodeStatus HandleDone(ReadOnlySpan<byte> input, ref int offset, out MalformedReason reason)
    {
        reason = default;
        var rest = input[offset..];
        if(rest.Length < 2)
            return ChunkDecodeStatus.NeedMoreData;

        if (rest[..2].SequenceEqual(Separator))
        {
            _state = State.Done;
            offset += 2;
            return ChunkDecodeStatus.Completed;
        }

        reason = MalformedReason.MalformedChunk;
        return ChunkDecodeStatus.Malformed;
    }

}