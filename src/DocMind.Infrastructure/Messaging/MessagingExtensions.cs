using DocMind.Application.Documents;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DocMind.Infrastructure.Messaging;

public static class MessagingExtensions
{
    /// <summary>
    /// Registra MassTransit como publisher sobre RabbitMQ. Consumidores são
    /// registrados independentemente (ex.: pelo DocMind.Worker). Aqui somente
    /// expomos <see cref="IDocumentEventPublisher"/> para a camada de aplicação.
    /// </summary>
    public static IServiceCollection AddDocMindMessagingPublisher(this IServiceCollection services)
    {
        services.AddMassTransit(x =>
        {
            x.SetKebabCaseEndpointNameFormatter();
            x.UsingRabbitMq(
                (ctx, cfg) =>
                {
                    var config = ctx.GetRequiredService<IConfiguration>()
                        .GetSection(RabbitMqOptions.SectionName)
                        .Get<RabbitMqOptions>() ?? new RabbitMqOptions();
                    config.Validate();

                    cfg.Host(
                        config.Host,
                        config.Port,
                        config.VirtualHost,
                        h =>
                        {
                            h.Username(config.Username);
                            h.Password(config.Password);
                        }
                    );
                }
            );
        });

        services.AddScoped<IDocumentEventPublisher, MassTransitDocumentEventPublisher>();
        return services;
    }
}

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string Host { get; init; } = "localhost";
    public ushort Port { get; init; } = 5672;
    public string VirtualHost { get; init; } = "/";
    public string Username { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Username))
        {
            throw new InvalidOperationException("RabbitMq:Username must be configured.");
        }
        if (string.IsNullOrWhiteSpace(Password))
        {
            throw new InvalidOperationException("RabbitMq:Password must be configured.");
        }
    }
}
