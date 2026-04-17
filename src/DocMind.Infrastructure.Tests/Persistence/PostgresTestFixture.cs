using DocMind.Application.Tenancy;
using DocMind.Domain.Tenancy;
using DocMind.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace DocMind.Infrastructure.Tests.Persistence;

/// <summary>
/// Sobe um container Postgres real por coleção de testes, aplica as migrations
/// (incluindo políticas de RLS) e expõe factories para criar DbContexts com
/// diferentes tenants correntes.
///
/// Detalhe importante: RLS é ignorada por usuários SUPERUSER. O Testcontainers
/// cria um usuário admin como superuser, então precisamos:
///   1. Aplicar migrations com o superuser (cria o schema)
///   2. Criar um role não-privilegiado (app) e conceder acesso ao schema
///   3. Conectar os testes com esse role para que RLS se aplique de verdade
/// </summary>
public sealed class PostgresTestFixture : IAsyncLifetime
{
    private const string AppUser = "docmind_app";
    private const string AppPassword = "app-pw-test";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:17-alpine")
        .WithDatabase("docmind")
        .WithUsername("docmind_admin")
        .WithPassword("admin-pw-test")
        .Build();

    private string _appConnectionString = string.Empty;

    public async Task InitializeAsync()
    {
        await _container.StartAsync().ConfigureAwait(false);

        // 1. Aplica migrations com superuser
        var adminCs = _container.GetConnectionString();
        await using (
            var db = CreateContext(adminCs, new StubCurrentTenant(null), useInterceptor: false)
        )
        {
            await db.Database.MigrateAsync().ConfigureAwait(false);
        }

        // 2. Cria role não-privilegiado e concede acesso ao schema
        await using (var conn = new NpgsqlConnection(adminCs))
        {
            await conn.OpenAsync().ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"""
                CREATE ROLE {AppUser} LOGIN PASSWORD '{AppPassword}';
                GRANT USAGE ON SCHEMA docmind TO {AppUser};
                GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA docmind TO {AppUser};
                ALTER DEFAULT PRIVILEGES IN SCHEMA docmind
                    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO {AppUser};
                """;
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        // 3. Connection string do app (usada por todos os testes)
        var builder = new NpgsqlConnectionStringBuilder(adminCs)
        {
            Username = AppUser,
            Password = AppPassword,
        };
        _appConnectionString = builder.ConnectionString;
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public DocMindDbContext CreateContext(TenantId? tenant) =>
        CreateContext(_appConnectionString, new StubCurrentTenant(tenant), useInterceptor: true);

    private static DocMindDbContext CreateContext(
        string connectionString,
        ICurrentTenant currentTenant,
        bool useInterceptor
    )
    {
        var optionsBuilder = new DbContextOptionsBuilder<DocMindDbContext>().UseNpgsql(
            connectionString,
            npg => npg.MigrationsHistoryTable("__ef_migrations_history", "docmind")
        );

        if (useInterceptor)
        {
            optionsBuilder.AddInterceptors(new TenantSessionInterceptor(currentTenant));
        }

        return new DocMindDbContext(optionsBuilder.Options);
    }

    private sealed class StubCurrentTenant : ICurrentTenant
    {
        public StubCurrentTenant(TenantId? tenantId)
        {
            TenantId = tenantId;
        }

        public TenantId? TenantId { get; }
        public bool IsAuthenticated => TenantId is not null;

        public TenantId Require() =>
            TenantId ?? throw new InvalidOperationException("No tenant set.");
    }
}
