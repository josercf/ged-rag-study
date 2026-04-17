using DocMind.Domain.Tenancy;

namespace DocMind.Application.Processing;

/// <summary>
/// Porta para armazenamento de embeddings. Implementação usa Qdrant. Todos os
/// métodos exigem tenantId explícito — a implementação grava como payload e
/// filtra em queries (AUTZ-04).
/// </summary>
public interface IVectorStore
{
    /// <summary>
    /// Grava os chunks e seus embeddings no vector store. Operação idempotente
    /// por (documentId, chunkIndex) — re-processamentos sobrescrevem.
    /// </summary>
    Task UpsertChunksAsync(
        TenantId tenantId,
        Guid documentId,
        IReadOnlyList<VectorChunk> chunks,
        CancellationToken cancellationToken = default
    );

    /// <summary>Remove todos os chunks de um documento (soft-delete ou reprocess).</summary>
    Task RemoveDocumentAsync(
        TenantId tenantId,
        Guid documentId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Busca por similaridade vetorial. O filtro por <paramref name="tenantId"/>
    /// é obrigatório e aplicado como <c>Must</c> no payload — garante isolamento
    /// (AUTZ-04). <paramref name="documentScope"/> restringe adicionalmente a um
    /// conjunto de documentos (útil em RAG com escopo explícito).
    /// </summary>
    Task<IReadOnlyList<VectorSearchHit>> SearchAsync(
        TenantId tenantId,
        ReadOnlyMemory<float> queryEmbedding,
        int topK,
        double minScore,
        IReadOnlyCollection<Guid>? documentScope,
        CancellationToken cancellationToken = default
    );
}

public sealed record VectorChunk(int Index, string Text, ReadOnlyMemory<float> Embedding);

public sealed record VectorSearchHit(Guid DocumentId, int ChunkIndex, string ChunkText, double Score);
