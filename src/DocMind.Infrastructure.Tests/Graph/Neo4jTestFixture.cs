using DocMind.Infrastructure.Graph;
using Microsoft.Extensions.Logging.Abstractions;
using Neo4j.Driver;
using Testcontainers.Neo4j;

namespace DocMind.Infrastructure.Tests.Graph;

public sealed class Neo4jTestFixture : IAsyncLifetime
{
    private readonly Neo4jContainer _container = new Neo4jBuilder()
        .WithImage("neo4j:5.26-community")
        .Build();

    public IDriver Driver { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync().ConfigureAwait(false);

        Driver = GraphDatabase.Driver(
            _container.GetConnectionString(),
            AuthTokens.None
        );
    }

    public async Task DisposeAsync()
    {
        await Driver.DisposeAsync().ConfigureAwait(false);
        await _container.DisposeAsync().ConfigureAwait(false);
    }

    public DocMind.Application.Graph.IGraphRepository CreateRepository() =>
        new Neo4jGraphRepository(Driver, NullLogger<Neo4jGraphRepository>.Instance);

    public async Task ResetAsync()
    {
        await using var session = Driver.AsyncSession();
        await session
            .ExecuteWriteAsync(async tx =>
            {
                await tx.RunAsync("MATCH (n) DETACH DELETE n").ConfigureAwait(false);
                return 0;
            })
            .ConfigureAwait(false);
    }
}
