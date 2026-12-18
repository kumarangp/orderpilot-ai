using System.Globalization;
using OrderPilot.Core.Rag;

namespace OrderPilot.Tests;

public class TextChunkerTests
{
    private readonly TextChunker _chunker = new(maxChars: 300, overlapChars: 60);

    private static string Paragraphs(int count, int length) =>
        string.Join("\n\n", Enumerable.Range(1, count).Select(i => $"Paragraph {i} " + new string('x', length - 13).Replace("xxxxx", "word ")));

    [Fact]
    public void ShortPage_GivesOneChunkOnPageOne()
    {
        var chunks = _chunker.Chunk(["Returns are accepted within 30 days."]);

        var chunk = Assert.Single(chunks);
        Assert.Equal(1, chunk.PageNumber);
        Assert.Equal(0, chunk.ChunkIndex);
    }

    [Fact]
    public void LongPage_IsSplit_AndNoChunkIsFarOverTheLimit()
    {
        var chunks = _chunker.Chunk([Paragraphs(12, 100)]);

        Assert.True(chunks.Count > 1);
        Assert.All(chunks, c => Assert.True(c.Content.Length <= 300 + 60 + 2, $"chunk was {c.Content.Length} chars"));
    }

    [Fact]
    public void ConsecutiveChunks_Overlap()
    {
        var chunks = _chunker.Chunk([Paragraphs(12, 100)]);

        var startOfSecond = chunks[1].Content[..20];
        Assert.Contains(startOfSecond, chunks[0].Content);
    }

    [Fact]
    public void ChunksNeverCrossPages_AndIndexesKeepCounting()
    {
        var chunks = _chunker.Chunk(["Page one text.", "Page two text."]);

        Assert.Equal(new[] { 1, 2 }, chunks.Select(c => c.PageNumber));
        Assert.Equal(new[] { 0, 1 }, chunks.Select(c => c.ChunkIndex));
    }

    [Fact]
    public void EmptyOrWhitespacePages_GiveNoChunks()
    {
        Assert.Empty(_chunker.Chunk(["", "   \n\n  "]));
    }
}

public class EmbeddingMathTests
{
    [Fact]
    public void FitTo_TruncatesAndNormalisesToLengthOne()
    {
        var big = Enumerable.Range(1, 3072).Select(i => (float)i).ToArray();

        var fitted = EmbeddingMath.FitTo(big);

        Assert.Equal(768, fitted.Length);
        var length = Math.Sqrt(fitted.Sum(x => (double)x * x));
        Assert.Equal(1.0, length, precision: 5);
    }

    [Fact]
    public void FitTo_TooFewDimensions_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => EmbeddingMath.FitTo(new float[100]));
    }

    [Fact]
    public void ToJson_UsesInvariantCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");   // a culture that writes 0,5
            Assert.Equal("[0.5,-1]", EmbeddingMath.ToJson([0.5f, -1f]));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
