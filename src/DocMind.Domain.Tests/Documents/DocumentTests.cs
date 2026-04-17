using DocMind.Domain.Documents;
using DocMind.Domain.Tenancy;

namespace DocMind.Domain.Tests.Documents;

[Trait("Category", "Unit")]
public sealed class DocumentTests
{
    private static readonly TenantId Tenant = new(Guid.NewGuid());
    private static readonly FileHash Hash = FileHash.FromBytes("content"u8.ToArray());

    [Fact]
    public void Upload_SetsInvariantFields_AndRaisesEvent()
    {
        var clock = new FakeClock(DateTime.UtcNow);

        var doc = Document.Upload(Tenant, "report.pdf", "application/pdf", 1024, Hash, clock);

        doc.Id.Should().NotBe(Guid.Empty);
        doc.TenantId.Should().Be(Tenant);
        doc.Filename.Should().Be("report.pdf");
        doc.SizeBytes.Should().Be(1024);
        doc.Status.Should().Be(DocumentStatus.Received);
        doc.StorageKey.Value.Should().StartWith($"tenant-{Tenant.Value}/");
        doc.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<DocumentUploaded>();
    }

    [Theory]
    [InlineData("", "application/pdf", 100)]
    [InlineData("file.pdf", "", 100)]
    [InlineData("file.pdf", "application/pdf", 0)]
    [InlineData("file.pdf", "application/pdf", -1)]
    public void Upload_RejectsInvalidInputs(string filename, string mime, long size)
    {
        var act = () => Document.Upload(Tenant, filename, mime, size, Hash);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void TransitionTo_FollowsHappyPath()
    {
        var doc = Document.Upload(Tenant, "a.pdf", "application/pdf", 10, Hash);

        doc.TransitionTo(DocumentStatus.Extracting);
        doc.TransitionTo(DocumentStatus.Embedding);
        doc.TransitionTo(DocumentStatus.Classifying);
        doc.TransitionTo(DocumentStatus.Processed);

        doc.Status.Should().Be(DocumentStatus.Processed);
        doc.DomainEvents.Should().Contain(e => e is DocumentProcessed);
    }

    [Fact]
    public void TransitionTo_RejectsBackwardJump()
    {
        var doc = Document.Upload(Tenant, "a.pdf", "application/pdf", 10, Hash);
        doc.TransitionTo(DocumentStatus.Extracting);

        var act = () => doc.TransitionTo(DocumentStatus.Received);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void TransitionTo_RejectsSkippingStages()
    {
        var doc = Document.Upload(Tenant, "a.pdf", "application/pdf", 10, Hash);

        var act = () => doc.TransitionTo(DocumentStatus.Processed);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void AssignSummary_StoresTrimmedValue_WhenInClassifying()
    {
        var doc = Document.Upload(Tenant, "a.pdf", "application/pdf", 10, Hash);
        doc.TransitionTo(DocumentStatus.Extracting);
        doc.TransitionTo(DocumentStatus.Embedding);
        doc.TransitionTo(DocumentStatus.Classifying);

        doc.AssignSummary("  Resumo sobre contrato.  ");

        doc.Summary.Should().Be("Resumo sobre contrato.");
    }

    [Fact]
    public void AssignSummary_NullOrBlank_ClearsField()
    {
        var doc = Document.Upload(Tenant, "a.pdf", "application/pdf", 10, Hash);
        doc.TransitionTo(DocumentStatus.Extracting);
        doc.TransitionTo(DocumentStatus.Embedding);
        doc.TransitionTo(DocumentStatus.Classifying);
        doc.AssignSummary("inicial");

        doc.AssignSummary("   ");

        doc.Summary.Should().BeNull();
    }

    [Theory]
    [InlineData(DocumentStatus.Received)]
    [InlineData(DocumentStatus.Extracting)]
    public void AssignSummary_Throws_BeforeClassifying(DocumentStatus state)
    {
        var doc = Document.Upload(Tenant, "a.pdf", "application/pdf", 10, Hash);
        if (state == DocumentStatus.Extracting)
        {
            doc.TransitionTo(DocumentStatus.Extracting);
        }

        var act = () => doc.AssignSummary("qualquer coisa");

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Fail_FromAnyNonTerminalStateIsAllowed()
    {
        var doc = Document.Upload(Tenant, "a.pdf", "application/pdf", 10, Hash);
        doc.TransitionTo(DocumentStatus.Extracting);

        doc.Fail("corrupted pdf");

        doc.Status.Should().Be(DocumentStatus.Failed);
        doc.FailureReason.Should().Be("corrupted pdf");
        doc.DomainEvents.Should().Contain(e => e is DocumentFailed);
    }

    [Fact]
    public void Fail_AfterProcessedIsRejected()
    {
        var doc = Document.Upload(Tenant, "a.pdf", "application/pdf", 10, Hash);
        doc.TransitionTo(DocumentStatus.Extracting);
        doc.TransitionTo(DocumentStatus.Embedding);
        doc.TransitionTo(DocumentStatus.Classifying);
        doc.TransitionTo(DocumentStatus.Processed);

        var act = () => doc.Fail("late error");

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Fail_RejectsBlankReason()
    {
        var doc = Document.Upload(Tenant, "a.pdf", "application/pdf", 10, Hash);

        var act = () => doc.Fail("");

        act.Should().Throw<ArgumentException>();
    }

    private sealed class FakeClock : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FakeClock(DateTime utc)
        {
            _now = new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
        }

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
