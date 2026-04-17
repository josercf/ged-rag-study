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
}

public sealed record VectorChunk(int Index, string Text, ReadOnlyMemory<float> Embedding);
