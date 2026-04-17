using DocMind.Domain.Tenancy;

namespace DocMind.Domain.Tests.Tenancy;

[Trait("Category", "Unit")]
public sealed class TenantIdTests
{
    [Fact]
    public void Constructor_RejectsEmptyGuid()
    {
        var act = () => new TenantId(Guid.Empty);

        act.Should().Throw<ArgumentException>().WithParameterName("value");
    }

    [Fact]
    public void Constructor_AcceptsValidGuid()
    {
        var id = Guid.NewGuid();

        var tenant = new TenantId(id);

        tenant.Value.Should().Be(id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_RejectsMissingInput(string? raw)
    {
        var act = () => TenantId.Parse(raw);

        act.Should().Throw<ArgumentException>().WithParameterName("raw");
    }

    [Fact]
    public void Parse_RejectsMalformedGuid()
    {
        var act = () => TenantId.Parse("not-a-guid");

        act.Should().Throw<FormatException>();
    }

    [Fact]
    public void Parse_SucceedsOnValidGuid()
    {
        var id = Guid.NewGuid();

        var tenant = TenantId.Parse(id.ToString());

        tenant.Value.Should().Be(id);
    }

    [Fact]
    public void Equality_IsValueBased()
    {
        var id = Guid.NewGuid();

        var left = new TenantId(id);
        var right = new TenantId(id);

        left.Should().Be(right);
        (left == right).Should().BeTrue();
    }

    [Fact]
    public void ToString_ReturnsGuidString()
    {
        var id = Guid.NewGuid();
        var tenant = new TenantId(id);

        tenant.ToString().Should().Be(id.ToString());
    }
}
