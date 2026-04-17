using DocMind.Application.Documents;

namespace DocMind.Application.Tests.Documents;

[Trait("Category", "Unit")]
public sealed class FilenameSanitizerTests
{
    [Theory]
    [InlineData("../../../etc/passwd", "passwd")]
    [InlineData("/tmp/secret.pdf", "secret.pdf")]
    // Em Unix, backslash não é separador — sanitizer troca runs de caracteres
    // inseguros por um único '_', preservando segurança sem depender de path cross-OS.
    [InlineData("C:\\Windows\\System32\\config.pdf", "C_Windows_System32_config.pdf")]
    [InlineData("normal-report.pdf", "normal-report.pdf")]
    public void Sanitize_StripsPathComponents(string input, string expected)
    {
        FilenameSanitizer.Sanitize(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("a?b*c<d>e.pdf", "a_b_c_d_e.pdf")]
    [InlineData("bad|name.pdf", "bad_name.pdf")]
    public void Sanitize_ReplacesUnsafeChars(string input, string expected)
    {
        FilenameSanitizer.Sanitize(input).Should().Be(expected);
    }

    [Fact]
    public void Sanitize_StripsControlChars()
    {
        var input = "doc\x01name.pdf";

        FilenameSanitizer.Sanitize(input).Should().Be("doc_name.pdf");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Sanitize_RejectsBlank(string? input)
    {
        var act = () => FilenameSanitizer.Sanitize(input!);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Sanitize_RejectsOnlyDots()
    {
        var act = () => FilenameSanitizer.Sanitize("...");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Sanitize_TruncatesOverlong()
    {
        var longName = new string('a', 300) + ".pdf";

        var cleaned = FilenameSanitizer.Sanitize(longName);

        cleaned.Length.Should().Be(255);
    }
}
