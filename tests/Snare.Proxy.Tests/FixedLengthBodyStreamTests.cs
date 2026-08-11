using System.Text;
using Snare.Proxy.Streams;
using Snare.Proxy.Tests.Helper;

namespace Snare.Proxy.Tests; 

public class FixedLengthBodyStreamTests
{
    [Fact]
    public void Read_BodyEntirelyInLeftover_DeliversFullBody()
    {
        // Arrange
        var rawInput = "HelloWorld";
        long fixedLength = 10;
        var leftOver = Encoding.ASCII.GetBytes(rawInput);
        var buffer = new byte[20];
        var networkStream = new FragmentedStream([], 1);
        var stream = new FixedLengthBodyStream(leftOver, networkStream, fixedLength);
        
        // Test
        var byteRead = stream.Read(buffer);

        // Assert
        Assert.Equal(fixedLength, byteRead);
        Assert.Equal("HelloWorld", Encoding.ASCII.GetString(buffer, 0, byteRead));
        Assert.Equal(0, stream.Read(buffer)); //End Of Stream
    }

    [Fact]
    public void Read_BodySplitLeftoverAndNetwork_DeliversFullBody()
    {
        // Arrange
        var rawInput = "Hello";
        long fixedLength = 10;
        var leftOver = Encoding.ASCII.GetBytes(rawInput);
        var buffer = new byte[20];
        var networkPaquet = Encoding.ASCII.GetBytes("World");
        var networkStream = new FragmentedStream(networkPaquet, 1);
        var stream = new FixedLengthBodyStream(leftOver, networkStream, fixedLength);
        var accumalatedBytes = new List<byte>();
        int n;

        // Test
        while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
            accumalatedBytes.AddRange(buffer[..n]);
        
        // Assert
        Assert.Equal("HelloWorld", Encoding.ASCII.GetString(accumalatedBytes.ToArray()));
        Assert.Equal(0, stream.Read(buffer)); //End Of Stream
    }

    [Fact]
    public void Read_BodyEntirelyFromNetwork_DeliversFullBody()
    {
        // Arrange
        var rawInput = "HelloWorld";
        long fixedLength = 10;
        var networkPaquet = Encoding.ASCII.GetBytes(rawInput);
        var leftOver = new byte[0];
        var buffer = new byte[10];
        var networkStream = new FragmentedStream(networkPaquet, 1);
        var stream = new FixedLengthBodyStream(leftOver, networkStream, fixedLength);
        var accumalatedBytes = new List<byte>();
        int n;

        // Test
        while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
            accumalatedBytes.AddRange(buffer[..n]);

        // Assert
        Assert.Equal("HelloWorld", Encoding.ASCII.GetString(accumalatedBytes.ToArray()));
        Assert.Equal(0, stream.Read(buffer)); //End Of Stream
    }

    [Fact]
    public void Read_LeftoverLongerThanContentLength_DeliversOnlyNBytes()
    {
        // Arrange
        var rawInput = "HelloWorldXXzzzzwww";
        long fixedLength = 10;
        var leftOver = Encoding.ASCII.GetBytes(rawInput);
        var buffer = new byte[20];
        var networkStream = new FragmentedStream([], 1);
        var stream = new FixedLengthBodyStream(leftOver, networkStream, fixedLength);
        var accumalatedBytes = new List<byte>();
        int n;

        // Test
        while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
            accumalatedBytes.AddRange(buffer[..n]);

        // Assert
        Assert.Equal(fixedLength, accumalatedBytes.Count);
        Assert.Equal("HelloWorld", Encoding.ASCII.GetString(accumalatedBytes.ToArray()));
        Assert.Equal(0, stream.Read(buffer)); //End Of Stream
    }

    [Fact]
    public void Read_NetworkClosesBeforeContentLength_Throws()
    {
        // Arrange
        var rawInput = "HelloW";
        long fixedLength = 10;
        var data = Encoding.ASCII.GetBytes(rawInput);
        var buffer = new byte[10];
        var networkStream = new FragmentedStream(data, 1);
        var stream = new FixedLengthBodyStream(Array.Empty<byte>(), networkStream, fixedLength);
        
        // Test
        Assert.Throws<IOException>(() =>
        {
            var accumalatedBytes = new List<byte>();
            int n;

            while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
                accumalatedBytes.AddRange(buffer[..n]);
        });

    }
}