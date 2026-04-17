using DocMind.Application.Graph;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Neo4j.Driver;

namespace DocMind.Infrastructure.Graph;

public static class GraphExtensions
{
    public static IServiceCollection AddDocMindGraph(this IServiceCollection services)
    {
        services.AddOptions<Neo4jOptions>().BindConfiguration(Neo4jOptions.SectionName);

        services.AddSingleton<IDriver>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<Neo4jOptions>>().Value;
            opts.Validate();
            return GraphDatabase.Driver(opts.Uri, AuthTokens.Basic(opts.Username, opts.Password));
        });

        services.AddScoped<IGraphRepository, Neo4jGraphRepository>();
        return services;
    }
}

public sealed class Neo4jOptions
{
    public const string SectionName = "Neo4j";

    public string Uri { get; init; } = "bolt://localhost:7687";
    public string Username { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Uri))
        {
            throw new InvalidOperationException("Neo4j:Uri must be configured.");
        }
        if (string.IsNullOrWhiteSpace(Username))
        {
            throw new InvalidOperationException("Neo4j:Username must be configured.");
        }
        if (string.IsNullOrWhiteSpace(Password))
        {
            throw new InvalidOperationException("Neo4j:Password must be configured.");
        }
    }
}
