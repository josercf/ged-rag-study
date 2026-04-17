namespace DocMind.Application.Search;

/// <summary>
/// Abstração mínima para chat completion (prompt → resposta). Implementação
/// produtiva chama Gemma3 via Ollama. Abstrair permite substituir o LLM em
/// testes e, no futuro, trocar por outro modelo sem tocar no RAG.
/// </summary>
public interface IChatCompletionService
{
    Task<string> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default
    );
}
