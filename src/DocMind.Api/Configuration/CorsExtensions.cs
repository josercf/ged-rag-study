namespace DocMind.Api.Configuration;

internal static class CorsExtensions
{
    /// <summary>
    /// Política CORS restritiva para o SPA. Aceita apenas origens listadas
    /// em Cors:AllowedOrigins (HDR-05 em security-requirements.md) — nunca
    /// wildcard em produção. Em dev, localhost + 127.0.0.1 cobrem o Chrome
    /// tanto em IPv4 quanto resolução de nomes.
    ///
    /// Usa DefaultPolicy (não nomeada) para que preflights OPTIONS sejam
    /// tratados antes do routing — evita problemas em que o pipeline tenta
    /// rotear o OPTIONS para uma action que não existe e devolve 404/405
    /// sem headers CORS.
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
            options.AddDefaultPolicy(policy =>
            {
                if (origins.Length == 0)
                {
                    // Sem configuração: CORS fica desligado. Requests
                    // cross-origin falharão explicitamente por falta de header.
                    return;
                }

                policy
                    .WithOrigins(origins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials()
                    .WithExposedHeaders("X-Correlation-ID");
            });
        });

        return services;
    }
}
