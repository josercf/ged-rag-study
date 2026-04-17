using DocMind.Application.Processing;
using DocMind.Application.Search;
using DocMind.Domain.Tenancy;

namespace DocMind.Api.Tests.SearchFlow;

public sealed class FakeVectorStore : IVectorStore
{
    public List<TenantId> SearchTenants { get; } = new();
    public IReadOnlyList<VectorSearchHit> NextResults { get; set; } = Array.Empty<VectorSearchHit>();

    public Task UpsertChunksAsync(
        TenantId tenantId,
        Guid documentId,
        IReadOnlyList<VectorChunk> chunks,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    public Task RemoveDocumentAsync(TenantId tenantId, Guid documentId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<IReadOnlyList<VectorSearchHit>> SearchAsync(
        TenantId tenantId,
        ReadOnlyMemory<float> queryEmbedding,
        int topK,
        double minScore,
        IReadOnlyCollection<Guid>? documentScope,
        CancellationToken cancellationToken = default
    )
    {
        SearchTenants.Add(tenantId);
        return Task.FromResult(NextResults);
    }
}

public sealed class FakeEmbedder : IEmbeddingService
{
    public Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken = default) =>
        Task.FromResult(new float[] { 0.1f, 0.2f, 0.3f });

    public Task<IReadOnlyList<float[]>> EmbedBatchAsync(
        IReadOnlyList<string> texts,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<float[]>>(texts.Select(_ => new float[] { 0.1f }).ToArray());
}

public sealed class FakeChat : IChatCompletionService
{
    public int Calls { get; private set; }
    public string Response { get; set; } = "Resposta fabricada pelo fake.";

    public Task<string> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default
    )
    {
        Calls++;
        return Task.FromResult(Response);
    }
}
