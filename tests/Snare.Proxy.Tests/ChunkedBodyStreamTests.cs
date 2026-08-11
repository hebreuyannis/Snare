using System.Text;
using Snare.Proxy.Streams;
using Snare.Proxy.Tests.Helper;

namespace Snare.Proxy.Tests; 

public class ChunkedBodyStreamTests
{
    [Fact]
    public void Read_BodyEntirelyInLeftover_DeliversFullDecodedBody()
    {
        // Arrange
        var rawInput = "a\r\nHelloWorld\r\n0\r\n\r\n";
        var leftOver = Encoding.ASCII.GetBytes(rawInput);
        var buffer = new byte[20];
        var networkStream = new FragmentedStream([], 10);
        var stream = new ChunkedBodyStream(leftOver, networkStream);
        
        // Test
        var numRead = stream.Read(buffer, 0, buffer.Length);
        
        // Assert
        Assert.Equal(10, numRead);
        Assert.Equal("HelloWorld", Encoding.ASCII.GetString(buffer, 0, numRead));
        Assert.Equal(0, stream.Read(buffer)); 
    }

    [Fact]
    public void Read_BodyChunkedBetweenLeftoverAndNetwork_DeliversFullBody()
    {
        // Arrange
        var rawInput = "5\r\nHello\r\n";
        var leftOver = Encoding.ASCII.GetBytes(rawInput);
        var networkPaquet = Encoding.ASCII.GetBytes("5\r\nWorld\r\n0\r\n\r\n");
        var buffer = new byte[20];
        var networkStream = new FragmentedStream(networkPaquet, 10);
        var stream = new ChunkedBodyStream(leftOver, networkStream);
        var accumalatedBytes = new List<byte>();
        int n;

        // Test
        while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
            accumalatedBytes.AddRange(buffer[..n]);
        
        // Assert
        Assert.Equal("HelloWorld", Encoding.ASCII.GetString(accumalatedBytes.ToArray(), 0, 10));
        Assert.Equal(0, stream.Read(buffer)); 
    }

    [Fact]
    public void Read_BodyEntirelyChunkedInNetwork_DeliversFullBody()
    {
        // Arrange
        var networkPaquet = Encoding.ASCII.GetBytes("5\r\nWorld\r\n0\r\n\r\n");
        var buffer = new byte[20];
        var networkStream = new FragmentedStream(networkPaquet, 10);
        var stream = new ChunkedBodyStream(Array.Empty<byte>(), networkStream);
        var accumalatedBytes = new List<byte>();
        int n;

        // Test
        while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
            accumalatedBytes.AddRange(buffer[..n]);
        
        // Assert
        Assert.Equal("World", Encoding.ASCII.GetString(accumalatedBytes.ToArray(), 0, 5));
        Assert.Equal(0, stream.Read(buffer)); 
    }

    [Fact]
    public void Read_ChunkedArrivesFragmented_DeliversFullBody()
    {
        // Arrange
        var networkPaquet = Encoding.ASCII.GetBytes("5\r\nHello\r\n6\r\n World\r\n0\r\n\r\n");
        var buffer = new byte[20];
        var networkStream = new FragmentedStream(networkPaquet, 1);
        var stream = new ChunkedBodyStream(Array.Empty<byte>(), networkStream);
        var accumalatedBytes = new List<byte>();
        int n;

        // Test
        while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
            accumalatedBytes.AddRange(buffer[..n]);
        
        // Assert
        Assert.Equal("Hello World", Encoding.ASCII.GetString(accumalatedBytes.ToArray(), 0, accumalatedBytes.Count));
        Assert.Equal(0, stream.Read(buffer)); 
    }

    [Fact]
    public void Read_BodyWithSmallBuffer_DeliversFullBody()
    {
        // Arrange
        var networkPaquet = Encoding.ASCII.GetBytes("5\r\nHello\r\n6\r\n World\r\n0\r\n\r\n");
        var buffer = new byte[1];
        var networkStream = new FragmentedStream(networkPaquet, 1);
        var stream = new ChunkedBodyStream(Array.Empty<byte>(), networkStream);
        var accumalatedBytes = new List<byte>();
        int n;

        // Test
        while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
            accumalatedBytes.AddRange(buffer[..n]);
        
        // Assert
        Assert.Equal("Hello World", Encoding.ASCII.GetString(accumalatedBytes.ToArray(), 0, accumalatedBytes.Count));
        Assert.Equal(0, stream.Read(buffer)); 
    }

    [Fact]
    public void Read_ChunkedBodyMalformed_Throws()
    {
        // Arrange
        var networkPaquet = Encoding.ASCII.GetBytes("Zr\r\nHello\r\n6\r\n World\r\n0\r\n\r\n");
        var buffer = new byte[1];
        var networkStream = new FragmentedStream(networkPaquet, 1);
        var stream = new ChunkedBodyStream(Array.Empty<byte>(), networkStream);
        var accumalatedBytes = new List<byte>();
        int n;

        // Test & Assert
        Assert.Throws<IOException>(() =>
        {
            while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
                accumalatedBytes.AddRange(buffer[..n]);
        });
    }

    [Fact]
    public void Read_DecodedLargerThanBuffer_DeliversAllAcrossReads()
    {
        var rawInput = "a\r\nHelloWorld\r\n0\r\n\r\n";   // 'a' = 10 en hexa
        var leftOver = Encoding.ASCII.GetBytes(rawInput);
        var networkStream = new FragmentedStream([], 1);   
        var stream = new ChunkedBodyStream(leftOver, networkStream);

        var buffer = new byte[4]; 
        var accumulated = new List<byte>();
        int n;
        while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
            accumulated.AddRange(buffer[..n]);

        // Si le surplus décodé est perdu, on n'aura pas les 10 octets
        Assert.Equal("HelloWorld", Encoding.ASCII.GetString(accumulated.ToArray()));
    }
}