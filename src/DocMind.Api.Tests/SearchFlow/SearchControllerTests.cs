using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DocMind.Api.Tests.TestAuth;
using DocMind.Application.Processing;

namespace DocMind.Api.Tests.SearchFlow;

/// <summary>
/// Cobertura do SearchController: validação de parâmetros, isolamento por
/// tenant (tenant vem SEMPRE do JWT), RAG sem contexto curto-circuita sem
/// tocar no LLM, RAG com contexto devolve referências.
/// </summary>
[Trait("Category", "Integration")]
[Collection("SearchFlow")]
public sealed class SearchControllerTests : IAsyncLifetime, IDisposable
{
    private readonly SearchApiFactory _factory = new();

    public Task InitializeAsync() => _factory.InitializeAsync();

    public Task DisposeAsync() => _factory.DisposeAsync();

    public void Dispose() => _factory.Dispose();

    private HttpClient Client(Guid tenantId)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            _factory.Tokens.Create(tenantId)
        );
        return client;
    }

    [Fact]
    public async Task Search_WithoutToken_Returns401()
    {
        using var client = _factory.CreateClient();
        using var response = await client.PostAsJsonAsync(
            "/api/v1/search",
            new { query = "contratos" }
        );

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Search_WithEmptyQuery_Returns400()
    {
        using var client = Client(Guid.NewGuid());
        using var response = await client.PostAsJsonAsync("/api/v1/search", new { query = "" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Search_WithTopKAbove50_Returns400()
    {
        using var client = Client(Guid.NewGuid());
        using var response = await client.PostAsJsonAsync(
            "/api/v1/search",
            new { query = "foo", topK = 100 }
        );

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Search_UsesTenantFromJwt_NotFromBody()
    {
        var tenantId = Guid.NewGuid();
        _factory.Vectors.NextResults = Array.Empty<VectorSearchHit>();

        using var client = Client(tenantId);
        using var response = await client.PostAsJsonAsync(
            "/api/v1/search",
            new { query = "contrato", topK = 5, minScore = 0.5 }
        );

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _factory.Vectors.SearchTenants.Should().ContainSingle();
        _factory.Vectors.SearchTenants[0].Value.Should().Be(tenantId);
    }

    [Fact]
    public async Task Ask_WhenNoHits_SkipsLlm_AndReturnsDefaultAnswer()
    {
        _factory.Vectors.NextResults = Array.Empty<VectorSearchHit>();
        using var client = Client(Guid.NewGuid());

        using var response = await client.PostAsJsonAsync(
            "/api/v1/search/ask",
            new { question = "quem assinou o contrato?" }
        );

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<RagResponse>();
        body.Should().NotBeNull();
        body!.Answer.Should().StartWith("Não encontrei");
        body.References.Should().BeEmpty();
        _factory.Chat.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Ask_WithHits_CallsLlm_AndReturnsReferences()
    {
        var docId = Guid.NewGuid();
        _factory.Vectors.NextResults = new[]
        {
            new VectorSearchHit(docId, 0, "Trecho A sobre o contrato.", 0.92),
            new VectorSearchHit(docId, 1, "Trecho B sobre as partes envolvidas.", 0.81),
        };
        _factory.Chat.Response = "O contrato foi assinado entre as partes [1][2].";

        using var client = Client(Guid.NewGuid());
        using var response = await client.PostAsJsonAsync(
            "/api/v1/search/ask",
            new { question = "quem assinou?" }
        );

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<RagResponse>();
        body.Should().NotBeNull();
        body!.Answer.Should().Contain("contrato");
        body.References.Should().HaveCount(2);
        body.References.Should().OnlyContain(r => r.DocumentId == docId);
        _factory.Chat.Calls.Should().Be(1);
    }

    private sealed record RagResponse(string Answer, IReadOnlyList<RagReferenceDto> References);

    private sealed record RagReferenceDto(
        Guid DocumentId,
        int ChunkIndex,
        string Excerpt,
        double Score
    );
}
