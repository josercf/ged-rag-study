namespace DocMind.Application.Processing;

/// <summary>
/// Porta para geração de embeddings. Implementação produtiva chama bge-m3 via
/// Ollama (ADR-0003). Vetor de 1024 dimensões por entrada.
/// </summary>
public interface IEmbeddingService
{
    /// <summary>Gera embedding para um único texto.</summary>
    Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken = default);

    /// <summary>Gera embeddings em batch — mais eficiente ao chamar Ollama.</summary>
    Task<IReadOnlyList<float[]>> EmbedBatchAsync(
        IReadOnlyList<string> texts,
        CancellationToken cancellationToken = default
    );
}
