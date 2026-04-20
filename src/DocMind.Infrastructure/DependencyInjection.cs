using DocMind.Application.Auditing;
using DocMind.Application.Documents;
using DocMind.Application.Persistence;
using DocMind.Infrastructure.Persistence;
using DocMind.Infrastructure.Persistence.Repositories;
using DocMind.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Minio;

namespace DocMind.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registra infraestrutura do DocMind. As opções são resolvidas
    /// **preguiçosamente** a partir do DI — nunca capturadas do parâmetro
    /// <c>configuration</c> no momento do registro. Isso garante que overrides
    /// feitos após o registro (ex.: WebApplicationFactory em testes) sejam
    /// respeitados.
    /// </summary>
    public static IServiceCollection AddDocMindInfrastructure(this IServiceCollection services)
    {
        services.AddOptions<MinioOptions>().BindConfiguration(MinioOptions.SectionName);
        services.AddOptions<UploadOptions>().BindConfiguration(UploadOptions.SectionName);
        services.TryAddSingletonTimeProvider();

        AddPostgres(services);
        AddMinio(services);

        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<ILabelRepository, LabelRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        // UploadDocumentHandler depende de IDocumentEventPublisher, que só é
        // registrado no API (via AddDocMindMessagingPublisher). O worker não
        // usa o handler — registramos apenas onde o publisher também existe
        // em AddDocMindApiHandlers.

        return services;
    }

    /// <summary>
    /// Registros específicos da API — handlers que dependem do publisher
    /// de eventos. Chamar APENAS no host da API (não no Worker).
    /// </summary>
    public static IServiceCollection AddDocMindApiHandlers(this IServiceCollection services)
    {
        services.AddScoped<UploadDocumentHandler>();
        return services;
    }

    private static void AddPostgres(IServiceCollection services)
    {
        services.AddScoped<TenantSessionInterceptor>();
        services.AddDbContext<DocMindDbContext>(
            (sp, options) =>
            {
                var cfg = sp.GetRequiredService<IConfiguration>();
                var connectionString =
                    cfg.GetConnectionString("DocMind")
                    ?? throw new InvalidOperationException(
                        "ConnectionStrings:DocMind must be configured."
                    );

                options.UseNpgsql(
                    connectionString,
                    npg => npg.MigrationsHistoryTable("__ef_migrations_history", "docmind")
                );
                options.AddInterceptors(sp.GetRequiredService<TenantSessionInterceptor>());
            }
        );
    }

    private static void AddMinio(IServiceCollection services)
    {
        services.AddSingleton<IMinioClient>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<MinioOptions>>().Value;
            options.Validate();
            return new MinioClient()
                .WithEndpoint(options.Endpoint)
                .WithCredentials(options.AccessKey, options.SecretKey)
                .WithSSL(options.UseSsl)
                .Build();
        });

        services.AddScoped<IStorageService, MinioStorageService>();
    }

    private static void TryAddSingletonTimeProvider(this IServiceCollection services) =>
        services.AddSingleton(TimeProvider.System);
}

public sealed class MinioOptions
{
    public const string SectionName = "Minio";

    public string Endpoint { get; init; } = string.Empty;
    public string AccessKey { get; init; } = string.Empty;
    public string SecretKey { get; init; } = string.Empty;
    public bool UseSsl { get; init; }

    /// <summary>
    /// Aplica SSE-S3 (AES-256 server-side) em cada upload. Requer que o MinIO
    /// tenha KES configurado (ou que o S3 gerencie chaves). Em dev, onde o
    /// compose roda MinIO sem KES, deve ficar <c>false</c> — caso contrário o
    /// servidor rejeita o multipart com HTML em vez de XML e o SDK explode
    /// desserializando. Em produção, onde KES está presente, deve ser
    /// <c>true</c> (CRY-02 / UP-05).
    /// </summary>
    public bool ServerSideEncryption { get; init; }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Endpoint))
        {
            throw new InvalidOperationException("Minio:Endpoint must be configured.");
        }
        if (string.IsNullOrWhiteSpace(AccessKey))
        {
            throw new InvalidOperationException("Minio:AccessKey must be configured.");
        }
        if (string.IsNullOrWhiteSpace(SecretKey))
        {
            throw new InvalidOperationException("Minio:SecretKey must be configured.");
        }
    }
}
