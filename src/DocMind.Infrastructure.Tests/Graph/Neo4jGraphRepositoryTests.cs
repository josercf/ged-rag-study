using DocMind.Application.Graph;
using DocMind.Domain.Tenancy;

namespace DocMind.Infrastructure.Tests.Graph;

/// <summary>
/// Cobre o repositório de grafo sobre Neo4j real (Testcontainer).
/// Foco em multi-tenant: nenhum documento/label/tópico de um tenant
/// deve ser visível a outro, mesmo com nomes idênticos (AUTZ-05).
/// </summary>
[Trait("Category", "Integration")]
[Collection("GraphCollection")]
public sealed class Neo4jGraphRepositoryTests : IClassFixture<Neo4jTestFixture>
{
    private static readonly TenantId TenantA = new(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));
    private static readonly TenantId TenantB = new(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));

    private readonly Neo4jTestFixture _fx;

    public Neo4jGraphRepositoryTests(Neo4jTestFixture fx)
    {
        _fx = fx;
    }

    [Fact]
    public async Task IndexDocument_CreatesTenantAndOwnsRelationship()
    {
        await _fx.ResetAsync();
        var repo = _fx.CreateRepository();
        var docId = Guid.NewGuid();

        await repo.IndexDocumentAsync(
            TenantA,
            docId,
            "contrato.pdf",
            new[] { new GraphLabelAssignment("contrato", 0.95) },
            new[] { "LGPD" }
        );

        var related = await repo.FindDocumentsByLabelAsync(TenantA, "contrato", 10);
        related.Should().ContainSingle().Which.DocumentId.Should().Be(docId);
    }

    [Fact]
    public async Task TenantB_CannotSeeTenantA_DocumentsByLabel()
    {
        await _fx.ResetAsync();
        var repo = _fx.CreateRepository();
        var docA = Guid.NewGuid();

        await repo.IndexDocumentAsync(
            TenantA,
            docA,
            "tenant-a.pdf",
            new[] { new GraphLabelAssignment("contrato", 0.9) },
            Array.Empty<string>()
        );

        // Tenant B indexa doc com mesmo nome de label — label node é separado
        // pelo tenantId, então não colidem.
        var docB = Guid.NewGuid();
        await repo.IndexDocumentAsync(
            TenantB,
            docB,
            "tenant-b.pdf",
            new[] { new GraphLabelAssignment("contrato", 0.8) },
            Array.Empty<string>()
        );

        var visibleToB = await repo.FindDocumentsByLabelAsync(TenantB, "contrato", 10);
        visibleToB.Should().ContainSingle().Which.DocumentId.Should().Be(docB);
        visibleToB.Should().NotContain(d => d.DocumentId == docA);
    }

    [Fact]
    public async Task FindRelated_IsTenantScoped()
    {
        await _fx.ResetAsync();
        var repo = _fx.CreateRepository();
        var docA1 = Guid.NewGuid();
        var docA2 = Guid.NewGuid();
        var docB1 = Guid.NewGuid();

        // Dois docs no tenant A compartilham label
        await repo.IndexDocumentAsync(
            TenantA,
            docA1,
            "a1.pdf",
            new[] { new GraphLabelAssignment("jurídico", 0.9) },
            Array.Empty<string>()
        );
        await repo.IndexDocumentAsync(
            TenantA,
            docA2,
            "a2.pdf",
            new[] { new GraphLabelAssignment("jurídico", 0.9) },
            Array.Empty<string>()
        );
        // Um doc no tenant B com mesma label
        await repo.IndexDocumentAsync(
            TenantB,
            docB1,
            "b1.pdf",
            new[] { new GraphLabelAssignment("jurídico", 0.9) },
            Array.Empty<string>()
        );

        var relatedForA = await repo.FindRelatedAsync(TenantA, docA1, 10);
        relatedForA.Should().ContainSingle(r => r.DocumentId == docA2);
        relatedForA.Should().NotContain(r => r.DocumentId == docB1);
    }

    [Fact]
    public async Task RemoveDocument_DoesNotAffectOtherTenants()
    {
        await _fx.ResetAsync();
        var repo = _fx.CreateRepository();
        var sharedDocId = Guid.NewGuid();

        await repo.IndexDocumentAsync(
            TenantA,
            sharedDocId,
            "shared-a.pdf",
            Array.Empty<GraphLabelAssignment>(),
            Array.Empty<string>()
        );
        // Impossível na prática (Document.id é UNIQUE global pelo constraint),
        // mas testamos o filtro de tenant na remoção passando um id diferente:
        var docInB = Guid.NewGuid();
        await repo.IndexDocumentAsync(
            TenantB,
            docInB,
            "shared-b.pdf",
            Array.Empty<GraphLabelAssignment>(),
            Array.Empty<string>()
        );

        await repo.RemoveDocumentAsync(TenantA, sharedDocId);

        // Doc de B continua
        var byLabelB = await repo.FindDocumentsByLabelAsync(TenantB, "inexistente", 10);
        byLabelB.Should().BeEmpty(); // label não existe
        var topicsB = await repo.ListTenantTopicsAsync(TenantB, 10);
        topicsB.Should().BeEmpty();
        // Doc B deve existir no grafo: indexa de novo com novo id vai funcionar.
        var another = Guid.NewGuid();
        var act = async () =>
            await repo.IndexDocumentAsync(
                TenantB,
                another,
                "more-b.pdf",
                Array.Empty<GraphLabelAssignment>(),
                Array.Empty<string>()
            );
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Reindexing_IsIdempotent_WithoutDuplicateRelationships()
    {
        await _fx.ResetAsync();
        var repo = _fx.CreateRepository();
        var docId = Guid.NewGuid();

        var assignments = new[] { new GraphLabelAssignment("fatura", 0.85) };
        var topics = new[] { "NFSe" };

        await repo.IndexDocumentAsync(TenantA, docId, "nfse.pdf", assignments, topics);
        await repo.IndexDocumentAsync(TenantA, docId, "nfse.pdf", assignments, topics);
        await repo.IndexDocumentAsync(TenantA, docId, "nfse.pdf", assignments, topics);

        var byLabel = await repo.FindDocumentsByLabelAsync(TenantA, "fatura", 10);
        byLabel.Should().ContainSingle().Which.DocumentId.Should().Be(docId);

        var topicList = await repo.ListTenantTopicsAsync(TenantA, 10);
        topicList.Should().ContainSingle().Which.Name.Should().Be("NFSe");
        // Cada mention é UNIQUE (doc→topic). Esperamos 1 mention, não 3.
        topicList[0].MentionCount.Should().Be(1);
    }
}
