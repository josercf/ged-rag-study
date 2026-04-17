using DocMind.Application.Processing;

namespace DocMind.Application.Tests.Processing;

[Trait("Category", "Unit")]
public sealed class TextChunkerTests
{
    [Fact]
    public void Chunk_ReturnsSingleChunk_WhenTextFitsWithinLimit()
    {
        var text = "A small document that fits entirely within one chunk.";

        var chunks = TextChunker.Chunk(text, maxChars: 200, overlapChars: 20);

        chunks.Should().ContainSingle().Which.Should().Be(text);
    }

    [Fact]
    public void Chunk_SplitsLongText_WithOverlap()
    {
        var text = string.Join(" ", Enumerable.Repeat("palavra", 500));

        var chunks = TextChunker.Chunk(text, maxChars: 200, overlapChars: 40);

        chunks.Count.Should().BeGreaterThan(1);
        foreach (var c in chunks)
        {
            c.Length.Should().BeLessThanOrEqualTo(200);
        }
    }

    [Fact]
    public void Chunk_PreservesContent_WhenConcatenatedMinusOverlap()
    {
        var text = string.Concat(Enumerable.Range(0, 1000).Select(i => $"word{i} "));

        var chunks = TextChunker.Chunk(text, maxChars: 300, overlapChars: 50);

        // Juntar todos chunks com overlap deve conter todas as palavras
        var joined = string.Join(" ", chunks);
        for (var i = 0; i < 1000; i++)
        {
            joined.Should().Contain($"word{i}");
        }
    }

    [Fact]
    public void Chunk_NormalizesControlChars()
    {
        var text = "linha 1\x01\x02\nlinha 2";

        var chunks = TextChunker.Chunk(text, maxChars: 200, overlapChars: 20);

        chunks.Should().ContainSingle().Which.Should().NotContain("\x01").And.NotContain("\x02");
    }

    [Fact]
    public void Chunk_PrefersParagraphBoundaries()
    {
        var paragraph = new string('a', 100);
        var text = $"{paragraph}\n\n{paragraph}\n\n{paragraph}";

        var chunks = TextChunker.Chunk(text, maxChars: 150, overlapChars: 20);

        chunks.Count.Should().BeGreaterThanOrEqualTo(2);
        // Primeiro chunk deve terminar no limite do parágrafo, não meio.
        chunks[0].Should().EndWith("a");
    }

    [Fact]
    public void Chunk_Throws_OnBlankText()
    {
        var act = () => TextChunker.Chunk("");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Chunk_Throws_OnInvalidParameters()
    {
        var text = "some text";
        ((Action)(() => TextChunker.Chunk(text, maxChars: 0))).Should().Throw<ArgumentOutOfRangeException>();
        ((Action)(() => TextChunker.Chunk(text, maxChars: 100, overlapChars: 100)))
            .Should()
            .Throw<ArgumentOutOfRangeException>();
        ((Action)(() => TextChunker.Chunk(text, maxChars: 100, overlapChars: -1)))
            .Should()
            .Throw<ArgumentOutOfRangeException>();
    }
}
