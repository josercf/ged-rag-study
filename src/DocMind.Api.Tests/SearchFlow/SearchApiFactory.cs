using DocMind.Api.Tests.UploadFlow;
using DocMind.Application.Processing;
using DocMind.Application.Search;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DocMind.Api.Tests.SearchFlow;

/// <summary>
/// Sobe a API completa (Postgres/MinIO/Rabbit reais) e substitui as
/// dependências de IA por fakes — mantém a lógica do SearchController,
/// rate limit, auth e audit log exercitados de verdade, sem Qdrant/Ollama.
/// </summary>
public sealed class SearchApiFactory : UploadApiFactory
{
    public FakeVectorStore Vectors { get; } = new();
    public FakeEmbedder Embedder { get; } = new();
    public FakeChat Chat { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IVectorStore>();
            services.AddSingleton<IVectorStore>(Vectors);

            services.RemoveAll<IEmbeddingService>();
            services.AddSingleton<IEmbeddingService>(Embedder);

            services.RemoveAll<IChatCompletionService>();
            services.AddSingleton<IChatCompletionService>(Chat);
        });
    }
}
