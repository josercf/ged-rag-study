using DocMind.Domain.Documents;
using DocMind.Domain.Tenancy;

namespace DocMind.Domain.Tests.Documents;

[Trait("Category", "Unit")]
public sealed class StorageKeyTests
{
    [Fact]
    public void For_FormatsTenantSlashDocument()
    {
        var tenantGuid = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var docGuid = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var tenant = new TenantId(tenantGuid);

        var key = StorageKey.For(tenant, docGuid);

        key.Value.Should().Be($"tenant-{tenantGuid}/{docGuid}");
    }

    [Fact]
    public void For_RejectsEmptyDocumentId()
    {
        var tenant = new TenantId(Guid.NewGuid());

        var act = () => StorageKey.For(tenant, Guid.Empty);

        act.Should().Throw<ArgumentException>().WithParameterName("documentId");
    }

    [Fact]
    public void BucketName_ComposesFromTenant()
    {
        var tenantGuid = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var tenant = new TenantId(tenantGuid);

        var bucket = StorageKey.BucketName(tenant);

        bucket.Should().Be($"tenant-{tenantGuid}");
    }
}
