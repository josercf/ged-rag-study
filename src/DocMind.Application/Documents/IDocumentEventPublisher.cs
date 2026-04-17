namespace DocMind.Application.Documents;

/// <summary>
/// Porta para publicação de eventos de documentos. Implementação usa o broker
/// configurado (RabbitMQ via MassTransit). Abstrair permite unit-test do
/// handler sem tocar no transporte.
/// </summary>
public interface IDocumentEventPublisher
{
    Task PublishUploadedAsync(
        DocumentUploadedMessage message,
        CancellationToken cancellationToken = default
    );
}
