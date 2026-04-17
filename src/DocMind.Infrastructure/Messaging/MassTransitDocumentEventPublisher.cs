using DocMind.Application.Documents;
using MassTransit;

namespace DocMind.Infrastructure.Messaging;

internal sealed class MassTransitDocumentEventPublisher : IDocumentEventPublisher
{
    private readonly IPublishEndpoint _bus;

    public MassTransitDocumentEventPublisher(IPublishEndpoint bus)
    {
        _bus = bus;
    }

    public Task PublishUploadedAsync(
        DocumentUploadedMessage message,
        CancellationToken cancellationToken = default
    ) => _bus.Publish(message, cancellationToken);
}
