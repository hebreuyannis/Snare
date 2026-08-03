using System.Text;
using Snare.Proxy.Http;

namespace Snare.Proxy.Tests;

public class HeaderCollectionTests
{
    [Fact]
    public void Lookup_IsCaseInsensitive()
    {
        // ARRANGE
        var header = new HeaderCollection([new HeaderField("Content-length", "15")]); 
        
        // TEST
        var result = header.GetValues("CONTENT-length");

        // ASSERT
        Assert.Single(result);
        Assert.Equal("15", result[0]);
    }

    [Fact]
    public void DuplicateHeaderName_KeepsAllValues()
    {
        // ARRANGE
        var header = new HeaderCollection([new HeaderField("Content-length", "15"), new HeaderField("Content-length", "30")]); 
        
        // TEST
        var result = header.GetValues("Content-length");

        // ASSERT
        Assert.True(result.Count == 2);
        Assert.Equal("15", result[0]);
        Assert.Equal("30", result[1]);
    }

    [Fact]
    public void EmptyValue_IsValidAndPreserved()
    {
        // ARRANGE
        var header = new HeaderCollection([new HeaderField("Content-length", string.Empty)]); 
        
        // TEST
        var result = header.GetValues("Content-length");

        // ASSERT
        Assert.True(result.Count == 1);
        Assert.Equal(string.Empty, result[0]);
    }

    [Fact]
    public void Enumeration_PreservesInsertionOrder()
    {
        // ARRANGE
        var header = new HeaderCollection([new HeaderField("Content-1", string.Empty), new HeaderField("Content-2", string.Empty)]); 
        
       // ASSERT
       Assert.Equal([new HeaderField("Content-1", string.Empty), new HeaderField("Content-2", string.Empty)], header);
    }
}