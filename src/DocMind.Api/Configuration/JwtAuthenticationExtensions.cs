using DocMind.Api.Tenancy;
using DocMind.Application.Tenancy;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace DocMind.Api.Configuration;

internal static class JwtAuthenticationExtensions
{
    /// <summary>
    /// Registra autenticação JWT validando tokens emitidos pelo Keycloak
    /// (realm <c>docmind</c>) e o acessor de tenant atual.
    /// </summary>
    public static IServiceCollection AddDocMindJwtAuth(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var jwt = configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
        jwt.Validate();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentTenant, HttpContextCurrentTenant>();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = jwt.Authority;
                options.Audience = jwt.Audience;
                options.RequireHttpsMetadata = jwt.RequireHttpsMetadata;
                options.MapInboundClaims = false; // preserva "sub", "tenant_id" como emitidos

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Authority,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "preferred_username",
                    RoleClaimType = "realm_access.roles",
                };

                // Diagnóstico em dev: motivo exato de 401 aparece em
                // dotnet run do Api sem precisar de breakpoint. Em prod,
                // Serilog recolhe via level Warning para não vazar tokens.
                options.IncludeErrorDetails = true;
                options.Events = new JwtBearerEvents
                {
                    OnAuthenticationFailed = ctx =>
                    {
                        var logger = ctx.HttpContext.RequestServices.GetRequiredService<
                            ILoggerFactory
                        >().CreateLogger("JwtBearerEvents");
                        logger.LogWarning(
                            ctx.Exception,
                            "JWT authentication failed: {Message}",
                            ctx.Exception.Message
                        );
                        return Task.CompletedTask;
                    },
                    OnChallenge = ctx =>
                    {
                        var logger = ctx.HttpContext.RequestServices.GetRequiredService<
                            ILoggerFactory
                        >().CreateLogger("JwtBearerEvents");
                        logger.LogWarning(
                            "JWT challenge issued: error={Error} description={Desc}",
                            ctx.Error,
                            ctx.ErrorDescription
                        );
                        return Task.CompletedTask;
                    },
                };
            });

        services.AddAuthorization(options =>
        {
            // Toda requisição autenticada precisa carregar tenant_id válido.
            // DefaultPolicy se aplica a endpoints com [Authorize] simples;
            // FallbackPolicy a endpoints sem atributo explícito.
            var policy = new Microsoft
                .AspNetCore
                .Authorization
                .AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireClaim(HttpContextCurrentTenant.ClaimName)
                .Build();

            options.DefaultPolicy = policy;
            options.FallbackPolicy = policy;
        });

        return services;
    }

    internal sealed class JwtOptions
    {
        public string Authority { get; init; } = string.Empty;
        public string Audience { get; init; } = string.Empty;
        public bool RequireHttpsMetadata { get; init; } = true;

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(Authority))
            {
                throw new InvalidOperationException(
                    "Jwt:Authority must be configured (Keycloak realm URL)."
                );
            }

            if (string.IsNullOrWhiteSpace(Audience))
            {
                throw new InvalidOperationException(
                    "Jwt:Audience must be configured (expected 'account' or client id)."
                );
            }
        }
    }
}
