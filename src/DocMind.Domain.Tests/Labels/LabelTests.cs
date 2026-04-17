using DocMind.Domain.Labels;
using DocMind.Domain.Tenancy;

namespace DocMind.Domain.Tests.Labels;

[Trait("Category", "Unit")]
public sealed class LabelTests
{
    private static readonly TenantId Tenant = new(Guid.NewGuid());

    [Fact]
    public void Create_TrimsAndLowercasesName()
    {
        var label = Label.Create(Tenant, "  Contrato  ");

        label.Name.Should().Be("contrato");
    }

    [Fact]
    public void Create_RejectsBlankName()
    {
        var act = () => Label.Create(Tenant, "   ");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_RejectsOverlongName()
    {
        var act = () => Label.Create(Tenant, new string('a', 65));
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ByAi_RejectsScoreOutOfRange()
    {
        var act = () => DocumentLabel.ByAi(Tenant, Guid.NewGuid(), Guid.NewGuid(), 1.1);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ByAi_AcceptsBoundaryScores()
    {
        var zero = DocumentLabel.ByAi(Tenant, Guid.NewGuid(), Guid.NewGuid(), 0.0);
        var one = DocumentLabel.ByAi(Tenant, Guid.NewGuid(), Guid.NewGuid(), 1.0);

        zero.Confidence.Should().Be(0.0);
        one.Confidence.Should().Be(1.0);
        zero.Source.Should().Be(LabelSource.Ai);
    }

    [Fact]
    public void ByHuman_AlwaysHasFullConfidence()
    {
        var dl = DocumentLabel.ByHuman(Tenant, Guid.NewGuid(), Guid.NewGuid());

        dl.Confidence.Should().Be(1.0);
        dl.Source.Should().Be(LabelSource.Human);
    }
}
