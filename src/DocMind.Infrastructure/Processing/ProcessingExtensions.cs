using DocMind.Application.Processing;
using DocMind.Application.Search;
using DocMind.Infrastructure.Search;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OllamaSharp;
using Qdrant.Client;

namespace DocMind.Infrastructure.Processing;

public static class ProcessingExtensions
{
    /// <summary>
    /// Registra as implementações do pipeline de processamento: extração de
    /// texto (PdfPig), embeddings (Ollama) e vector store (Qdrant).
    /// </summary>
    public static IServiceCollection AddDocMindProcessing(this IServiceCollection services)
    {
        services.AddOptions<OllamaOptions>().BindConfiguration(OllamaOptions.SectionName);
        services.AddOptions<QdrantOptions>().BindConfiguration(QdrantOptions.SectionName);

        services.AddSingleton<IOllamaApiClient>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<OllamaOptions>>().Value;
            return new OllamaApiClient(new Uri(opts.BaseUrl));
        });

        services.AddSingleton(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<QdrantOptions>>().Value;
            opts.Validate();
            return new QdrantClient(opts.Host, opts.Port, https: opts.UseHttps, apiKey: opts.ApiKey);
        });

        services.AddScoped<ITextExtractor, PdfPigTextExtractor>();
        services.AddScoped<IEmbeddingService, OllamaEmbeddingService>();
        services.AddScoped<IVectorStore, QdrantVectorStore>();
        services.AddScoped<IChatCompletionService, OllamaChatCompletionService>();
        services.AddScoped<IClassifier, OllamaClassifier>();

        return services;
    }
}

public sealed class QdrantOptions
{
    public const string SectionName = "Qdrant";

    public string Host { get; init; } = "localhost";
    public int Port { get; init; } = 6334;
    public bool UseHttps { get; init; }
    public string ApiKey { get; init; } = string.Empty;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Host))
        {
            throw new InvalidOperationException("Qdrant:Host must be configured.");
        }
        if (string.IsNullOrWhiteSpace(ApiKey))
        {
            throw new InvalidOperationException("Qdrant:ApiKey must be configured.");
        }
    }
}
