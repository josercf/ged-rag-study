using DocMind.Application.Processing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OllamaSharp;

namespace DocMind.Infrastructure.Processing;

/// <summary>
/// Gera embeddings bge-m3 via Ollama (ADR-0003). Dimensão fixa = 1024.
/// </summary>
internal sealed class OllamaEmbeddingService : IEmbeddingService
{
    private readonly IOllamaApiClient _client;
    private readonly OllamaOptions _options;
    private readonly ILogger<OllamaEmbeddingService> _log;

    public OllamaEmbeddingService(
        IOllamaApiClient client,
        IOptions<OllamaOptions> options,
        ILogger<OllamaEmbeddingService> log
    )
    {
        _client = client;
        _options = options.Value;
        _log = log;
    }

    public async Task<float[]> EmbedAsync(
        string text,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        var response = await _client
            .EmbedAsync(
                new OllamaSharp.Models.EmbedRequest
                {
                    Model = _options.EmbeddingModel,
                    Input = new List<string> { text },
                },
                cancellationToken
            )
            .ConfigureAwait(false);

        if (response.Embeddings is null || response.Embeddings.Count == 0)
        {
            throw new InvalidOperationException("Ollama returned no embeddings.");
        }

        return response.Embeddings[0];
    }

    public async Task<IReadOnlyList<float[]>> EmbedBatchAsync(
        IReadOnlyList<string> texts,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(texts);
        if (texts.Count == 0)
        {
            return [];
        }

        var response = await _client
            .EmbedAsync(
                new OllamaSharp.Models.EmbedRequest
                {
                    Model = _options.EmbeddingModel,
                    Input = texts.ToList(),
                },
                cancellationToken
            )
            .ConfigureAwait(false);

        if (response.Embeddings is null || response.Embeddings.Count != texts.Count)
        {
            _log.LogWarning(
                "Ollama returned {Got} embeddings for {Expected} inputs.",
                response.Embeddings?.Count ?? 0,
                texts.Count
            );
            throw new InvalidOperationException("Ollama batch size mismatch.");
        }

        return response.Embeddings.ToArray();
    }
}

public sealed class OllamaOptions
{
    public const string SectionName = "Ollama";

    public string BaseUrl { get; init; } = "http://localhost:11434";
    public string EmbeddingModel { get; init; } = "bge-m3";
    public string ChatModel { get; init; } = "gemma3";
}
