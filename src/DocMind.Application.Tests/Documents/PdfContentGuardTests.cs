using DocMind.Application.Documents;

namespace DocMind.Application.Tests.Documents;

[Trait("Category", "Unit")]
public sealed class PdfContentGuardTests
{
    [Fact]
    public async Task LooksLikePdf_AcceptsValidMagicBytes()
    {
        var content = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34 }; // %PDF-1.4
        using var stream = new MemoryStream(content);

        var looks = await PdfContentGuard.LooksLikePdfAsync(stream);

        looks.Should().BeTrue();
    }

    [Fact]
    public async Task LooksLikePdf_RejectsDifferentMagic()
    {
        var content = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A }; // PNG-ish
        using var stream = new MemoryStream(content);

        var looks = await PdfContentGuard.LooksLikePdfAsync(stream);

        looks.Should().BeFalse();
    }

    [Fact]
    public async Task LooksLikePdf_RejectsTooShortStream()
    {
        using var stream = new MemoryStream([0x25, 0x50]);

        var looks = await PdfContentGuard.LooksLikePdfAsync(stream);

        looks.Should().BeFalse();
    }

    [Fact]
    public async Task LooksLikePdf_RewindsStream()
    {
        var content = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0xAA, 0xBB, 0xCC };
        using var stream = new MemoryStream(content);

        await PdfContentGuard.LooksLikePdfAsync(stream);

        stream.Position.Should().Be(0);
    }

    [Fact]
    public async Task LooksLikePdf_RequiresSeekableStream()
    {
        using var nonSeekable = new NonSeekableStream();

        var act = async () => await PdfContentGuard.LooksLikePdfAsync(nonSeekable);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    private sealed class NonSeekableStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => 0;
        public override long Position
        {
            get => 0;
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count) => 0;

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
    }
}
