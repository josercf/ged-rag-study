using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace DocMind.Api.Tests.TestAuth;

/// <summary>
/// Sobe a API em memória substituindo a validação JWT para usar a chave pública
/// da <see cref="TestTokenFactory"/> em vez da descoberta OIDC real do Keycloak.
/// Mantém todo o restante do pipeline (middleware, políticas, CurrentTenant) tal
/// como em produção — essa é a fidelidade que o teste de integração nos compra.
/// </summary>
public sealed class TestAuthWebApplicationFactory : WebApplicationFactory<Program>
{
    public TestTokenFactory Tokens { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration(
            (_, cfg) =>
            {
                cfg.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Jwt:Authority"] = TestTokenFactory.Issuer,
                        ["Jwt:Audience"] = TestTokenFactory.Audience,
                        ["Jwt:RequireHttpsMetadata"] = "false",
                    }
                );
            }
        );

        builder.ConfigureTestServices(services =>
        {
            services.Configure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme,
                options =>
                {
                    // Sem metadata OIDC em teste — injetamos a chave pública diretamente.
                    options.Authority = null;
                    options.MetadataAddress = null!;
                    options.RequireHttpsMetadata = false;
                    options.TokenValidationParameters.IssuerSigningKey = Tokens.SigningKey;
                    options.TokenValidationParameters.ValidIssuer = TestTokenFactory.Issuer;
                    options.TokenValidationParameters.ValidAudience = TestTokenFactory.Audience;
                    options.TokenValidationParameters.ValidateIssuerSigningKey = true;
                    options.ConfigurationManager = null;
                    options.Configuration = null;
                }
            );
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Tokens.Dispose();
        }

        base.Dispose(disposing);
    }
}
