namespace DocMind.Domain.Documents;

/// <summary>
/// Estados do ciclo de vida de um documento no pipeline de processamento.
/// Transições válidas:
///   Received → Extracting → Embedding → Classifying → Processed
///   qualquer estado → Failed (terminal)
/// </summary>
public enum DocumentStatus
{
    Received = 0,
    Extracting = 1,
    Embedding = 2,
    Classifying = 3,
    Processed = 4,
    Failed = 99,
}
