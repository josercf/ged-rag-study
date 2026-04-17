namespace DocMind.Application.Search;

/// <summary>
/// Serviço de busca semântica + RAG. Implementação produtiva usa Ollama
/// (bge-m3 para embeddings, gemma3 para chat) sobre Qdrant.
///
/// Isolamento de tenant é responsabilidade da implementação — o tenant
/// corrente é obtido internamente via <c>ICurrentTenant</c> e NUNCA
/// aceito como parâmetro desta porta (defesa contra AUTZ-01).
/// </summary>
public interface ISemanticSearchService
{
    Task<IReadOnlyList<SearchResult>> SearchAsync(
        string query,
        int topK,
        double minScore,
        CancellationToken cancellationToken = default
    );

    Task<RagAnswer> AskAsync(
        string question,
        IReadOnlyCollection<Guid>? documentScope,
        CancellationToken cancellationToken = default
    );
}

public sealed record SearchResult(
    Guid DocumentId,
    string Title,
    double Score,
    string Excerpt,
    int ChunkIndex
);

public sealed record RagAnswer(string Answer, IReadOnlyList<RagReference> References);

public sealed record RagReference(Guid DocumentId, int ChunkIndex, string Excerpt, double Score);
