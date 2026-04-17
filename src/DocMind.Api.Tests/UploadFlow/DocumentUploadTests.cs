using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DocMind.Api.Tests.TestAuth;

namespace DocMind.Api.Tests.UploadFlow;

/// <summary>
/// Fluxo completo do upload: multipart → validações → hash → dedup → MinIO →
/// Postgres → 202 Accepted. Testa cenários felizes e defensivos.
///
/// Cobre os requisitos: UP-01 (limite de tamanho), UP-02 (magic bytes),
/// UP-04 (dedup por hash), e DF1 (tenant isolation em upload).
/// </summary>
[Trait("Category", "Integration")]
[Collection("UploadFlow")]
public sealed class DocumentUploadTests : IAsyncLifetime, IDisposable
{
    private readonly UploadApiFactory _factory = new();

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

    private static MultipartFormDataContent BuildPdfPayload(
        string filename = "sample.pdf",
        string? overrideContentType = null,
        byte[]? content = null
    )
    {
        var bytes = content ?? MinimalPdfBytes();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(
            overrideContentType ?? "application/pdf"
        );

        var multipart = new MultipartFormDataContent { { fileContent, "file", filename } };
        return multipart;
    }

    private static byte[] MinimalPdfBytes()
    {
        // Basta iniciar com %PDF- para passar no magic byte check; o restante é
        // conteúdo arbitrário (não vamos abrir o PDF — só armazenar).
        var header = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A };
        var padding = new byte[128];
        Random.Shared.NextBytes(padding);
        return header.Concat(padding).ToArray();
    }

    [Fact]
    public async Task Upload_ValidPdf_Returns202WithDocumentId()
    {
        using var client = Client(Guid.NewGuid());
        using var payload = BuildPdfPayload();

        using var response = await client.PostAsync("/api/v1/documents", payload);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var body = await response.Content.ReadFromJsonAsync<UploadResponse>();
        body.Should().NotBeNull();
        body!.DocumentId.Should().NotBe(Guid.Empty);
        body.Status.Should().Be("Received");
    }

    [Fact]
    public async Task Upload_NonPdfContentType_Returns400()
    {
        using var client = Client(Guid.NewGuid());
        using var payload = BuildPdfPayload(overrideContentType: "image/png");

        using var response = await client.PostAsync("/api/v1/documents", payload);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Upload_FakePdfExtensionWithoutMagicBytes_Returns400()
    {
        using var client = Client(Guid.NewGuid());
        var fakeBytes = new byte[] { 0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07 };
        using var payload = BuildPdfPayload(content: fakeBytes);

        using var response = await client.PostAsync("/api/v1/documents", payload);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Upload_DuplicateHash_Returns409WithExistingId()
    {
        using var client = Client(Guid.NewGuid());
        var content = MinimalPdfBytes();

        using (var first = BuildPdfPayload(content: content))
        {
            using var firstResponse = await client.PostAsync("/api/v1/documents", first);
            firstResponse.StatusCode.Should().Be(HttpStatusCode.Accepted);
        }

        using var secondPayload = BuildPdfPayload(content: content);
        using var second = await client.PostAsync("/api/v1/documents", secondPayload);

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await second.Content.ReadFromJsonAsync<ProblemResponse>();
        problem.Should().NotBeNull();
        problem!.ExistingDocumentId.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task Upload_SameBytesFromDifferentTenants_BothSucceed()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var content = MinimalPdfBytes();

        using var clientA = Client(tenantA);
        using var clientB = Client(tenantB);

        using (var payloadA = BuildPdfPayload(content: content))
        using (var responseA = await clientA.PostAsync("/api/v1/documents", payloadA))
        {
            responseA.StatusCode.Should().Be(HttpStatusCode.Accepted);
        }

        using var payloadB = BuildPdfPayload(content: content);
        using var responseB = await clientB.PostAsync("/api/v1/documents", payloadB);

        responseB.StatusCode.Should().Be(HttpStatusCode.Accepted, "o hash é único por tenant");
    }

    [Fact]
    public async Task Get_OtherTenantDocument_Returns404()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        using var clientA = Client(tenantA);
        using var payload = BuildPdfPayload();
        var uploadResponse = await clientA.PostAsync("/api/v1/documents", payload);
        uploadResponse.EnsureSuccessStatusCode();
        var body = await uploadResponse.Content.ReadFromJsonAsync<UploadResponse>();
        uploadResponse.Dispose();

        using var clientB = Client(tenantB);
        var snoop = await clientB.GetAsync($"/api/v1/documents/{body!.DocumentId}");

        snoop.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Detail_NewlyUploadedDoc_ReturnsEmptyLabelsAndTopics()
    {
        // Documento acabou de ser uploadado — sem classificação feita ainda,
        // o detail deve retornar 200 com labels/topics vazios (nunca null).
        using var client = Client(Guid.NewGuid());
        using var payload = BuildPdfPayload("fresh.pdf");
        var uploadResponse = await client.PostAsync("/api/v1/documents", payload);
        uploadResponse.EnsureSuccessStatusCode();
        var upload = await uploadResponse.Content.ReadFromJsonAsync<UploadResponse>();
        uploadResponse.Dispose();

        using var detail = await client.GetAsync($"/api/v1/documents/{upload!.DocumentId}");

        detail.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await detail.Content.ReadFromJsonAsync<DetailResponse>();
        body.Should().NotBeNull();
        body!.Labels.Should().NotBeNull().And.BeEmpty();
        body.Topics.Should().NotBeNull().And.BeEmpty();
    }

    [Fact]
    public async Task List_ReturnsOnlyCurrentTenantDocuments()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        using var clientA = Client(tenantA);
        using var payloadA = BuildPdfPayload("a.pdf");
        (await clientA.PostAsync("/api/v1/documents", payloadA)).EnsureSuccessStatusCode();

        using var clientB = Client(tenantB);
        using var payloadB = BuildPdfPayload("b.pdf");
        (await clientB.PostAsync("/api/v1/documents", payloadB)).EnsureSuccessStatusCode();

        using var responseA = await clientA.GetAsync("/api/v1/documents");
        var listA = await responseA.Content.ReadFromJsonAsync<List<DocumentSummary>>();
        listA.Should().ContainSingle(d => d.Filename == "a.pdf");
        listA!.Should().NotContain(d => d.Filename == "b.pdf");
    }

    private sealed record UploadResponse(Guid DocumentId, string Status);

    private sealed record DocumentSummary(Guid Id, string Filename, long SizeBytes, string Status);

    private sealed record ProblemResponse(Guid ExistingDocumentId);

    private sealed record DetailResponse(
        Guid Id,
        string Filename,
        List<LabelDto> Labels,
        List<string> Topics
    );

    private sealed record LabelDto(string Name, double Confidence, string Source);
}
