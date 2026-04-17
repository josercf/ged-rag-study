using System.Text;
using DocMind.Domain.Documents;

namespace DocMind.Domain.Tests.Documents;

[Trait("Category", "Unit")]
public sealed class FileHashTests
{
    [Fact]
    public void Constructor_RejectsEmpty()
    {
        var act = () => new FileHash("");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Constructor_RejectsWrongLength()
    {
        var act = () => new FileHash(new string('a', 63));
        act.Should().Throw<ArgumentException>().WithMessage("*64 chars*");
    }

    [Fact]
    public void Constructor_RejectsNonHex()
    {
        var act = () => new FileHash(new string('z', 64));
        act.Should().Throw<ArgumentException>().WithMessage("*Invalid hex*");
    }

    [Fact]
    public void Constructor_NormalizesToLowercase()
    {
        var upper = new string('A', 64);

        var hash = new FileHash(upper);

        hash.Value.Should().Be(new string('a', 64));
    }

    [Fact]
    public void FromBytes_ProducesStableHash()
    {
        var content = "hello"u8.ToArray();

        var first = FileHash.FromBytes(content);
        var second = FileHash.FromBytes(content);

        first.Should().Be(second);
        first.Value.Should().Be("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824");
    }

    [Fact]
    public async Task FromStreamAsync_MatchesFromBytes()
    {
        var content = "documento"u8.ToArray();
        using var stream = new MemoryStream(content);

        var streamed = await FileHash.FromStreamAsync(stream);
        var buffered = FileHash.FromBytes(content);

        streamed.Should().Be(buffered);
    }

    [Fact]
    public async Task FromStreamAsync_NullStream_Throws()
    {
        var act = async () => await FileHash.FromStreamAsync(null!);
        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
