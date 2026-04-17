using DocMind.Api.Tests.TestAuth;
using DocMind.Infrastructure;
using DocMind.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Testcontainers.Minio;
using Testcontainers.Neo4j;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace DocMind.Api.Tests.UploadFlow;

/// <summary>
/// Sobe a API completa com Postgres e MinIO reais (Testcontainers) e substitui
/// a autenticação do Keycloak pela chave RSA em memória usada pelos demais
/// testes. Cria role não-superuser para que RLS se aplique, como na FASE 3.
/// </summary>
public sealed class UploadApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public TestTokenFactory Tokens { get; } = new();

    private const string AppUser = "docmind_app";
    private const string AppPassword = "app-pw-test";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:17-alpine")
        .WithDatabase("docmind")
        .WithUsername("docmind_admin")
        .WithPassword("admin-pw-test")
        .Build();

    private readonly MinioContainer _minio = new MinioBuilder()
        .WithImage("minio/minio:RELEASE.2025-01-20T14-49-07Z")
        .WithUsername("minio-admin")
        .WithPassword("minio-admin-pw")
        .Build();

    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder()
        .WithImage("rabbitmq:4-management-alpine")
        .WithUsername("docmind")
        .WithPassword("rabbit-pw-test")
        .Build();

    // Senha fixa via env — simplifica o wiring no ConfigureAppConfiguration.
    private const string Neo4jPassword = "test-pw-12345";

    private readonly Neo4jContainer _neo4j = new Neo4jBuilder()
        .WithImage("neo4j:5.26-community")
        .WithEnvironment("NEO4J_AUTH", $"neo4j/{Neo4jPassword}")
        .Build();

    private string _appConnectionString = string.Empty;

    public async Task InitializeAsync()
    {
        await Task
            .WhenAll(
                _postgres.StartAsync(),
                _minio.StartAsync(),
                _rabbit.StartAsync(),
                _neo4j.StartAsync()
            )
            .ConfigureAwait(false);

        // Migrations como superuser
        var adminCs = _postgres.GetConnectionString();
        var adminOptions = new DbContextOptionsBuilder<DocMindDbContext>()
            .UseNpgsql(adminCs)
            .Options;
        await using (var db = new DocMindDbContext(adminOptions))
        {
            await db.Database.MigrateAsync();
        }

        // Role de aplicação (não-superuser) para RLS valer
        await using (var conn = new NpgsqlConnection(adminCs))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"""
                CREATE ROLE {AppUser} LOGIN PASSWORD '{AppPassword}';
                GRANT USAGE ON SCHEMA docmind TO {AppUser};
                GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA docmind TO {AppUser};
                ALTER DEFAULT PRIVILEGES IN SCHEMA docmind
                    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO {AppUser};
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        var appBuilder = new NpgsqlConnectionStringBuilder(adminCs)
        {
            Username = AppUser,
            Password = AppPassword,
            // Evita flakiness de reverse-DNS em alguns macOS builds do .NET.
            Host = "localhost",
        };
        _appConnectionString = appBuilder.ConnectionString;
    }

    public new Task DisposeAsync() =>
        Task.WhenAll(
            _postgres.DisposeAsync().AsTask(),
            _minio.DisposeAsync().AsTask(),
            _rabbit.DisposeAsync().AsTask(),
            _neo4j.DisposeAsync().AsTask()
        );

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // MinioContainer.GetConnectionString() pode retornar hostname interno do
        // Docker network. Para um cliente que roda no host, precisamos do endpoint
        // exposto: GetMappedPublicPort + localhost.
        var host = _minio.Hostname;
        var port = _minio.GetMappedPublicPort(9000);
        var minioEndpoint = $"{host}:{port}";

        builder.ConfigureAppConfiguration(
            (_, cfg) =>
                cfg.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Jwt:Authority"] = TestTokenFactory.Issuer,
                        ["Jwt:Audience"] = TestTokenFactory.Audience,
                        ["Jwt:RequireHttpsMetadata"] = "false",
                        ["ConnectionStrings:DocMind"] = _appConnectionString,
                        ["Minio:Endpoint"] = minioEndpoint,
                        ["Minio:AccessKey"] = "minio-admin",
                        ["Minio:SecretKey"] = "minio-admin-pw",
                        ["Minio:UseSsl"] = "false",
                        ["RabbitMq:Host"] = _rabbit.Hostname,
                        ["RabbitMq:Port"] = _rabbit.GetMappedPublicPort(5672).ToString(
                            System.Globalization.CultureInfo.InvariantCulture
                        ),
                        ["RabbitMq:VirtualHost"] = "/",
                        ["RabbitMq:Username"] = "docmind",
                        ["RabbitMq:Password"] = "rabbit-pw-test",
                        ["Neo4j:Uri"] = $"bolt://{_neo4j.Hostname}:{_neo4j.GetMappedPublicPort(7687)}",
                        ["Neo4j:Username"] = "neo4j",
                        ["Neo4j:Password"] = Neo4jPassword,
                    }
                )
        );

        builder.ConfigureTestServices(services =>
        {
            services.Configure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme,
                options =>
                {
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
