namespace DocMind.Application.Processing;

/// <summary>
/// Classifica um documento a partir do texto extraído. Implementação produtiva
/// usa Gemma 4 via Ollama; retorna categoria principal, labels secundárias
/// (com confiança), tópicos mencionados e resumo curto.
///
/// Convenções:
///  - Se o classificador não tiver confiança suficiente, retorna categoria
///    "sem-categoria" e labels vazias — **não alucina**.
///  - Labels com confiança &lt; 0.5 são descartadas pela aplicação antes de
///    persistir (conforme PLANNING / FASE 5.4).
///  - Timeout recomendado pelo chamador: 30s (LLM local pode demorar).
/// </summary>
public interface IClassifier
{
    Task<Classification> ClassifyAsync(
        string text,
        CancellationToken cancellationToken = default
    );
}

public sealed record Classification(
    string Category,
    IReadOnlyList<ClassifiedLabel> Labels,
    IReadOnlyList<string> Topics,
    string Summary,
    string Language
);

public sealed record ClassifiedLabel(string Name, double Confidence);
