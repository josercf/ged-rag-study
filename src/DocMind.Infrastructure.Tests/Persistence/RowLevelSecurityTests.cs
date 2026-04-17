using DocMind.Domain.Documents;
using DocMind.Domain.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace DocMind.Infrastructure.Tests.Persistence;

/// <summary>
/// Cobertura ponta-a-ponta das políticas de RLS aplicadas na migration inicial.
/// Usa container Postgres real para garantir que a proteção funciona no motor,
/// não apenas em filtros de aplicação.
///
/// Cobre:
///   AUTZ-02/03 — RLS + SET app.tenant_id por comando
///   AUTZ-01    — tenant definido pelo servidor, nunca pelo cliente
///   DF1        — vazamento cross-tenant é bloqueado pelo Postgres
/// </summary>
[Trait("Category", "Integration")]
public sealed class RowLevelSecurityTests : IClassFixture<PostgresTestFixture>
{
    private readonly PostgresTestFixture _fx;
    private static readonly TenantId TenantA = new(
        Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")
    );
    private static readonly TenantId TenantB = new(
        Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")
    );

    public RowLevelSecurityTests(PostgresTestFixture fx)
    {
        _fx = fx;
    }

    [Fact]
    public async Task TenantB_CannotSeeTenantADocuments()
    {
        await SeedDocumentForAsync(TenantA, "from-a.pdf");

        await using var dbB = _fx.CreateContext(TenantB);
        var visibleToB = await dbB.Documents.ToListAsync();

        visibleToB.Should().BeEmpty("RLS filtra pelo tenant corrente");
    }

    [Fact]
    public async Task TenantA_SeesOwnDocuments()
    {
        await SeedDocumentForAsync(TenantA, "mine.pdf");

        await using var dbA = _fx.CreateContext(TenantA);
        var visible = await dbA.Documents.ToListAsync();

        visible.Should().ContainSingle(d => d.Filename == "mine.pdf");
    }

    [Fact]
    public async Task UnauthenticatedSession_SeesNothing()
    {
        await SeedDocumentForAsync(TenantA, "secret-a.pdf");
        await SeedDocumentForAsync(TenantB, "secret-b.pdf");

        await using var dbAnon = _fx.CreateContext(tenant: null);
        var visible = await dbAnon.Documents.ToListAsync();

        visible.Should().BeEmpty("sessão sem tenant não acessa dados");
    }

    [Fact]
    public async Task FindByHash_DoesNotLeakAcrossTenants()
    {
        var contentForA = Guid.NewGuid().ToByteArray();
        var hash = FileHash.FromBytes(contentForA);
        await SeedDocumentForAsync(TenantA, "shared-hash.pdf", hash);

        await using var dbB = _fx.CreateContext(TenantB);
        var found = await dbB.Documents.FirstOrDefaultAsync(d => d.Hash == hash);

        found.Should().BeNull("hash de outro tenant é invisível mesmo conhecendo o valor");
    }

    [Fact]
    public async Task Writing_IsConfinedToCurrentTenant()
    {
        // Tenta forjar escrita: cria entidade com TenantId = A porém a sessão é B.
        // A cláusula WITH CHECK da RLS deve bloquear no INSERT.
        var content = Guid.NewGuid().ToByteArray();
        var forged = Document.Upload(
            TenantA, // ← tenantId do objeto
            "forged.pdf",
            "application/pdf",
            123,
            FileHash.FromBytes(content)
        );

        await using var dbB = _fx.CreateContext(TenantB); // ← sessão do tenant B
        dbB.Documents.Add(forged);

        var act = async () => await dbB.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    private async Task SeedDocumentForAsync(
        TenantId tenant,
        string filename,
        FileHash? hash = null
    )
    {
        var content = Guid.NewGuid().ToByteArray();
        var document = Document.Upload(
            tenant,
            filename,
            "application/pdf",
            content.LongLength,
            hash ?? FileHash.FromBytes(content)
        );

        await using var db = _fx.CreateContext(tenant);
        db.Documents.Add(document);
        await db.SaveChangesAsync();
    }
}
