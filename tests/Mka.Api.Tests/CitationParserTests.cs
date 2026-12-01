using Mka.Rag;

namespace Mka.Api.Tests;

public class CitationParserTests
{
    [Fact]
    public void Extract_ReturnsDistinctSortedNumbers()
    {
        var result = CitationParser.Extract("Leak [3]. Seal [1][3].", sourceCount: 5);
        Assert.Equal(new[] { 1, 3 }, result);
    }

    [Fact]
    public void Extract_IgnoresNumbersOutsideTheSources()
    {
        var result = CitationParser.Extract("A [2]. B [9]. C [0].", sourceCount: 3);
        Assert.Equal(new[] { 2 }, result);
    }

    [Fact]
    public void Extract_ReturnsEmpty_WhenNothingIsCited()
    {
        var result = CitationParser.Extract("I could not find this in the maintenance manuals.", sourceCount: 5);
        Assert.Empty(result);
    }
}