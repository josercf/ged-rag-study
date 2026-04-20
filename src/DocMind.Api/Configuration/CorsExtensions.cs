namespace DocMind.Api.Configuration;

internal static class CorsExtensions
{
    public const string PolicyName = "docmind-spa";

    /// <summary>
    /// Política CORS restritiva para o SPA. Aceita apenas origens listadas
    /// em Cors:AllowedOrigins (HDR-05 em security-requirements.md) — nunca
    /// wildcard em produção. Em dev, localhost + 127.0.0.1 cobrem o Chrome
    /// tanto em IPv4 quanto resolução de nomes.
    /// </summary>
    public static IServiceCollection AddDocMindCors(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var origins =
            configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? Array.Empty<string>();

        services.AddCors(options =>
        {
            options.AddPolicy(
                PolicyName,
                policy =>
                {
                    if (origins.Length == 0)
                    {
                        // Sem configuração: CORS fica desligado (nenhuma
                        // origem permitida). Endpoints same-origin continuam
                        // funcionando; cross-origin falha explicitamente.
                        return;
                    }

                    policy
                        .WithOrigins(origins)
                        .AllowAnyHeader()
                        .AllowAnyMethod()
                        .AllowCredentials()
                        .WithExposedHeaders("X-Correlation-ID");
                }
            );
        });

        return services;
    }
}
