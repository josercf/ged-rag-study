using System.Security.Cryptography;
using System.Text;
using DocMind.Application.Documents;
using DocMind.Application.Processing;
using DocMind.Application.Search;
using DocMind.Application.Tenancy;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace DocMind.Infrastructure.Search;

/// <summary>
/// Orquestração de busca semântica e RAG.
///
/// Fluxo de SearchAsync:
///   query → embedding (cache 5min) → Qdrant.SearchAsync(tenant corrente) →
///   hydrate com metadados do DB → SearchResult[]
///
/// Fluxo de AskAsync:
///   question → embedding → busca top 5 com minScore 0.7 →
///   se vazio, resposta default (sem LLM) →
///   senão, prompt com contexto numerado → LLM (gemma3) → RagAnswer
///
/// Segurança:
///   - tenant_id em todas as queries vem de ICurrentTenant.Require()
///   - conteúdo da query, resposta e chunks nunca são logados (AUD-03)
/// </summary>
internal sealed class SemanticSearchService : ISemanticSearchService
{
    private const int RagTopK = 5;
    private const double RagMinScore = 0.7;
    private static readonly TimeSpan EmbeddingCacheTtl = TimeSpan.FromMinutes(5);

    private readonly IEmbeddingService _embeddings;
    private readonly IVectorStore _vectors;
    private readonly IDocumentRepository _documents;
    private readonly IChatCompletionService _chat;
    private readonly ICurrentTenant _currentTenant;
    private readonly IMemoryCache _cache;
    private readonly ILogger<SemanticSearchService> _log;

    public SemanticSearchService(
        IEmbeddingService embeddings,
        IVectorStore vectors,
        IDocumentRepository documents,
        IChatCompletionService chat,
        ICurrentTenant currentTenant,
        IMemoryCache cache,
        ILogger<SemanticSearchService> log
    )
    {
        _embeddings = embeddings;
        _vectors = vectors;
        _documents = documents;
        _chat = chat;
        _currentTenant = currentTenant;
        _cache = cache;
        _log = log;
    }

    public async Task<IReadOnlyList<SearchResult>> SearchAsync(
        string query,
        int topK,
        double minScore,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        if (topK is < 1 or > 50)
        {
            throw new ArgumentOutOfRangeException(nameof(topK), "topK must be in [1, 50].");
        }
        if (minScore is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(minScore), "minScore must be in [0, 1].");
        }

        var tenant = _currentTenant.Require();
        var embedding = await GetQueryEmbeddingAsync(query, cancellationToken).ConfigureAwait(false);

        var hits = await _vectors
            .SearchAsync(tenant, embedding, topK, minScore, null, cancellationToken)
            .ConfigureAwait(false);

        if (hits.Count == 0)
        {
            return Array.Empty<SearchResult>();
        }

        // Hydrate: busca titles no DB (uma query por documento único)
        var results = new List<SearchResult>(hits.Count);
        var titleCache = new Dictionary<Guid, string>();
        foreach (var hit in hits)
        {
            if (!titleCache.TryGetValue(hit.DocumentId, out var title))
            {
                var doc = await _documents
                    .FindByIdAsync(hit.DocumentId, cancellationToken)
                    .ConfigureAwait(false);
                title = doc?.Filename ?? "(unknown)";
                titleCache[hit.DocumentId] = title;
            }

            results.Add(
                new SearchResult(
                    DocumentId: hit.DocumentId,
                    Title: title,
                    Score: hit.Score,
                    Excerpt: Truncate(hit.ChunkText, 400),
                    ChunkIndex: hit.ChunkIndex
                )
            );
        }

        return results;
    }

    public async Task<RagAnswer> AskAsync(
        string question,
        IReadOnlyCollection<Guid>? documentScope,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(question);

        var tenant = _currentTenant.Require();
        var embedding = await GetQueryEmbeddingAsync(question, cancellationToken)
            .ConfigureAwait(false);

        var hits = await _vectors
            .SearchAsync(tenant, embedding, RagTopK, RagMinScore, documentScope, cancellationToken)
            .ConfigureAwait(false);

        if (hits.Count == 0)
        {
            // Fast path: nunca chama o LLM sem contexto — evita alucinação
            // e custa zero de inferência (DF3 mitigation).
            return new RagAnswer(
                "Não encontrei informações relevantes nos seus documentos.",
                Array.Empty<RagReference>()
            );
        }

        var prompt = BuildRagPrompt(question, hits);
        var answer = await _chat
            .CompleteAsync(SystemPrompt, prompt, cancellationToken)
            .ConfigureAwait(false);

        var references = hits
            .Select(h => new RagReference(h.DocumentId, h.ChunkIndex, Truncate(h.ChunkText, 300), h.Score))
            .ToList();

        return new RagAnswer(answer.Trim(), references);
    }

    private const string SystemPrompt =
        "Você é um assistente que responde perguntas com base em documentos do usuário. "
            + "Use apenas as informações dos trechos fornecidos. "
            + "Se a resposta não estiver clara nos trechos, diga que não encontrou. "
            + "Cite os trechos por número quando relevante.";

    private static string BuildRagPrompt(string question, IReadOnlyList<VectorSearchHit> hits)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Trechos relevantes:");
        for (var i = 0; i < hits.Count; i++)
        {
            sb.Append('[').Append(i + 1).Append("] ").AppendLine(hits[i].ChunkText);
        }
        sb.AppendLine();
        sb.Append("Pergunta: ").AppendLine(question);
        return sb.ToString();
    }

    private async Task<ReadOnlyMemory<float>> GetQueryEmbeddingAsync(
        string query,
        CancellationToken cancellationToken
    )
    {
        var key = EmbeddingCacheKey(query);
        if (_cache.TryGetValue<float[]>(key, out var cached) && cached is not null)
        {
            return cached;
        }

        var vector = await _embeddings.EmbedAsync(query, cancellationToken).ConfigureAwait(false);
        _cache.Set(key, vector, EmbeddingCacheTtl);
        return vector;
    }

    private static string EmbeddingCacheKey(string query)
    {
        var normalized = query.Trim().ToLowerInvariant();
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(normalized), hash);
        return "search-emb:" + Convert.ToHexStringLower(hash);
    }

    private static string Truncate(string text, int maxChars) =>
        text.Length <= maxChars ? text : text[..maxChars] + "…";
}
