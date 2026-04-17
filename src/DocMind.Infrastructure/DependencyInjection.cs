using DocMind.Application.Auditing;
using DocMind.Application.Documents;
using DocMind.Application.Persistence;
using DocMind.Infrastructure.Persistence;
using DocMind.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DocMind.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddDocMindInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var connectionString =
            configuration.GetConnectionString("DocMind")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:DocMind must be configured."
            );

        services.AddScoped<TenantSessionInterceptor>();

        services.AddDbContext<DocMindDbContext>(
            (sp, options) =>
            {
                options.UseNpgsql(
                    connectionString,
                    npg => npg.MigrationsHistoryTable("__ef_migrations_history", "docmind")
                );
                options.AddInterceptors(sp.GetRequiredService<TenantSessionInterceptor>());
            }
        );

        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        return services;
    }
}
