using System.Buffers;
using System.Text;
using Snare.Proxy.Http;

namespace Snare.Proxy.Tests;

public class ChunkDecodeStatusTests
{
    [Fact]
    public void Decode_SingleChunk_ProducesPayloadAndCompletes()
    {
        // ARRANGE
        var decoder = new ChunkedDecoder();
        var output = new ArrayBufferWriter<byte>();
        var input = Encoding.ASCII.GetBytes("5\r\nHello\r\n0\r\n\r\n");

        // TEST
        var status = decoder.Decode(input, output, out int consumed, out MalformedReason reason);

        // ASSERT
        Assert.Equal(ChunkDecodeStatus.Completed, status);
        Assert.Equal("Hello", Encoding.ASCII.GetString(output.WrittenSpan));
        Assert.Equal(input.Length, consumed);
    }

    [Fact]
    public void Decode_MultipleChunks_ConcatenatesInOrder()
    {
        // ARRANGE
        var decoder = new ChunkedDecoder();
        var output = new ArrayBufferWriter<byte>();
        var input = Encoding.ASCII.GetBytes("5\r\nHello\r\n6\r\n World\r\n0\r\n\r\n");

        //TEST
        var status = decoder.Decode(input, output, out int consumed, out MalformedReason reason);
        
        // ASSERT
        Assert.Equal(ChunkDecodeStatus.Completed, status);
        Assert.Equal("Hello World", Encoding.ASCII.GetString(output.WrittenSpan));
        Assert.Equal(input.Length, consumed);
    }

    [Fact]
    public void Decode_TerminalZeroChunk_Completes()
    {
        // ARRANGE
        var decoder = new ChunkedDecoder();
        var output = new ArrayBufferWriter<byte>();
        var input = Encoding.ASCII.GetBytes("0\r\n\r\n");

        //TEST
        var status = decoder.Decode(input, output, out int consumed, out MalformedReason reason);
        
        // ASSERT
        Assert.Equal(ChunkDecodeStatus.Completed, status);
        Assert.Equal(input.Length, consumed);
    }

    [Fact]
    public void Decode_EmptyInput_ReturnsNeedMoreData()
    {
        // ARRANGE
        var decoder = new ChunkedDecoder();
        var output = new ArrayBufferWriter<byte>();
        var input = Array.Empty<byte>();

        //TEST
        var status = decoder.Decode(input, output, out int consumed, out MalformedReason reason);
        
        // ASSERT
        Assert.Equal(ChunkDecodeStatus.NeedMoreData, status);
        Assert.Equal(0, consumed);
    }

    [Fact]
    public void Decode_InputSplitMidData_ResumesAndCompletes()
    {
        // ARRANGE
        var decoder = new ChunkedDecoder();
        var output = new ArrayBufferWriter<byte>();
        var inputStart = Encoding.ASCII.GetBytes("5\r\nHello\r\n6\r\n W");
        var inputEnd = Encoding.ASCII.GetBytes("orld\r\n0\r\n\r\n");
        int consumed = 0;
        MalformedReason reason = default;

        //TEST
        var statusStart = decoder.Decode(inputStart, output, out consumed, out reason);
        Assert.Equal(ChunkDecodeStatus.NeedMoreData, statusStart);
        Assert.Equal("Hello W", Encoding.ASCII.GetString(output.WrittenSpan));

        var statusEnd = decoder.Decode(inputEnd, output, out consumed, out reason);
        Assert.Equal(ChunkDecodeStatus.Completed, statusEnd);
        // ASSERT
        
        Assert.Equal("Hello World", Encoding.ASCII.GetString(output.WrittenSpan));
        Assert.Equal(inputEnd.Length, consumed);
    }

    [Fact]
    public void Decode_InputSplitMidSize_ResumesAndCompletes()
    {
        // ARRANGE
        var decoder = new ChunkedDecoder();
        var output = new ArrayBufferWriter<byte>();

        // Les tronçons "réseau" tels qu'ils arrivent, coupés à des endroits gênants
        var chunk1 = Encoding.ASCII.GetBytes("5");                    
        var chunk2 = Encoding.ASCII.GetBytes("\r\nHello\r\n6\r");     
        var chunk3 = Encoding.ASCII.GetBytes("\n World\r\n0\r\n\r\n"); 

        // Taille incomplète (pas de \r\n) 
        var status1 = decoder.Decode(chunk1, output, out int consumed1, out MalformedReason reason1);
        Assert.Equal(ChunkDecodeStatus.NeedMoreData, status1);
        Assert.Equal(0, consumed1);
        Assert.Equal("", Encoding.ASCII.GetString(output.WrittenSpan));

        var input2 = Concat(chunk1[consumed1..], chunk2);            // "5" + "\r\nHello\r\n6\r"
        var status2 = decoder.Decode(input2, output, out int consumed2, out MalformedReason reason2);
        Assert.Equal(ChunkDecodeStatus.NeedMoreData, status2);
        Assert.Equal(10, consumed2);                                 // "5\r\nHello\r\n" consommé, "6\r" non consommé
        Assert.Equal("Hello", Encoding.ASCII.GetString(output.WrittenSpan));

        var input3 = Concat(input2[consumed2..], chunk3);           // "6\r" + "\n World\r\n0\r\n\r\n"
        var status3 = decoder.Decode(input3, output, out int consumed3, out MalformedReason reason3);
        Assert.Equal(ChunkDecodeStatus.Completed, status3);
        Assert.Equal(input3.Length, consumed3);                     // tout consommé cette fois

        // --- ASSERT final ---
        Assert.Equal("Hello World", Encoding.ASCII.GetString(output.WrittenSpan));
    }

    [Fact]
    public void Decode_HexChunkSize_ParsedAsBase16()
    {
        // ARRANGE
        var decoder = new ChunkedDecoder();
        var output = new ArrayBufferWriter<byte>();
        var input = Encoding.ASCII.GetBytes("a\r\nHelloWorld\r\n0\r\n\r\n");

        // TEST
        var status = decoder.Decode(input, output, out int consumed, out MalformedReason reason);

        // ASSERT
        Assert.Equal(ChunkDecodeStatus.Completed, status);
        Assert.Equal("HelloWorld", Encoding.ASCII.GetString(output.WrittenSpan));
        Assert.Equal(input.Length, consumed);
    }


    [Theory]
    [InlineData("g\r\nHelloWorld\r\n0\r\n\r\n")]
    [InlineData("Zy\r\nHelloWorld\r\n0\r\n\r\n")]
    [InlineData("eg\r\nHelloWorld\r\n0\r\n\r\n")]
    public void Decode_NonHexChunkSize_Rejects(string rawInput)
    {
        // ARRANGE
        var decoder = new ChunkedDecoder();
        var output = new ArrayBufferWriter<byte>();
        var input = Encoding.ASCII.GetBytes(rawInput);

        // TEST
        var status = decoder.Decode(input, output, out int consumed, out MalformedReason reason);

        // ASSERT
        Assert.Equal(ChunkDecodeStatus.Malformed, status);
        Assert.Equal(MalformedReason.InvalidChunkSize, reason);
    }

    [Fact]
    public void Decode_ChunkExtension_IsIgnored()
    {
        // ARRANGE
        var decoder = new ChunkedDecoder();
        var output = new ArrayBufferWriter<byte>();
        var input = Encoding.ASCII.GetBytes("5;name=value\r\nHello\r\n0\r\n\r\n");

        // TEST
        var status = decoder.Decode(input, output, out int consumed, out MalformedReason reason);

        // ASSERT
        Assert.Equal(ChunkDecodeStatus.Completed, status);
        Assert.Equal("Hello", Encoding.ASCII.GetString(output.WrittenSpan));
        Assert.Equal(input.Length, consumed);
    }

    [Fact]
    public void Decode_MissingCrlfAfterChunk_Rejects()
    {
        // ARRANGE
        var decoder = new ChunkedDecoder();
        var output = new ArrayBufferWriter<byte>();
        var input = Encoding.ASCII.GetBytes("5\r\nHelloXX0\r\n\r\n");

        // TEST
        var status = decoder.Decode(input, output, out int consumed, out MalformedReason reason);

        // ASSERT
        Assert.Equal(ChunkDecodeStatus.Malformed, status);
        Assert.Equal(MalformedReason.MalformedChunk, reason);
    }

    [Fact]
    public void Decode_BinaryPayload_NotCorrupted()
    {
        // ARRANGE
        var decoder = new ChunkedDecoder();
        var output = new ArrayBufferWriter<byte>();
        var input = Encoding.ASCII.GetBytes("4\r\nA\r\nB\r\n0\r\n\r\n");

        // TEST
        var status = decoder.Decode(input, output, out int consumed, out MalformedReason reason);

        // ASSERT
        Assert.Equal(ChunkDecodeStatus.Completed, status);
        Assert.Equal(new byte[] { (byte)'A', (byte)'\r', (byte)'\n', (byte)'B' }, output.WrittenSpan.ToArray());
        Assert.Equal(input.Length, consumed);
    }

    [Fact]
    public void Decode_ChunkSizeLargerThanData_Rejects()
    {
        // ARRANGE
        var decoder = new ChunkedDecoder();
        var output = new ArrayBufferWriter<byte>();
        var input = Encoding.ASCII.GetBytes("5\r\nHell\r\n\r\n");

        // TEST
        var status = decoder.Decode(input, output, out int consumed, out MalformedReason reason);

        // ASSERT
        Assert.Equal(ChunkDecodeStatus.Malformed, status);
        Assert.Equal(MalformedReason.MalformedChunk, reason);
    }


    private static byte[] Concat(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        var result = new byte[a.Length + b.Length];
        a.CopyTo(result);
        b.CopyTo(result.AsSpan(a.Length));
        return result;
    }
}