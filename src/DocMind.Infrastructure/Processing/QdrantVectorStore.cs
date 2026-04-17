using DocMind.Application.Processing;
using DocMind.Domain.Tenancy;
using Microsoft.Extensions.Logging;
using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace DocMind.Infrastructure.Processing;

/// <summary>
/// Qdrant como vector store. Uma única collection <c>documents</c> hospeda
/// todos os tenants; o isolamento é feito por filtro <c>tenant_id</c> no
/// payload, obrigatório em toda query (AUTZ-04).
///
/// Vetores dimensionais 1024 (bge-m3). Pontos são identificados por
/// <c>(documentId, chunkIndex)</c> — upsert é idempotente, útil para
/// reprocessamento.
/// </summary>
internal sealed class QdrantVectorStore : IVectorStore
{
    public const string CollectionName = "documents";
    public const ulong VectorSize = 1024;

    private readonly QdrantClient _client;
    private readonly ILogger<QdrantVectorStore> _log;
    private bool _collectionChecked;

    public QdrantVectorStore(QdrantClient client, ILogger<QdrantVectorStore> log)
    {
        _client = client;
        _log = log;
    }

    public async Task UpsertChunksAsync(
        TenantId tenantId,
        Guid documentId,
        IReadOnlyList<VectorChunk> chunks,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(chunks);
        if (chunks.Count == 0)
        {
            return;
        }

        await EnsureCollectionAsync(cancellationToken).ConfigureAwait(false);

        var points = new List<PointStruct>(chunks.Count);
        foreach (var chunk in chunks)
        {
            var point = new PointStruct
            {
                Id = new PointId { Uuid = BuildPointId(documentId, chunk.Index) },
                Vectors = chunk.Embedding.ToArray(),
            };
            point.Payload.Add("tenant_id", tenantId.Value.ToString());
            point.Payload.Add("document_id", documentId.ToString());
            point.Payload.Add("chunk_index", chunk.Index);
            point.Payload.Add("chunk_text", chunk.Text);
            points.Add(point);
        }

        await _client.UpsertAsync(CollectionName, points, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task RemoveDocumentAsync(
        TenantId tenantId,
        Guid documentId,
        CancellationToken cancellationToken = default
    )
    {
        await EnsureCollectionAsync(cancellationToken).ConfigureAwait(false);

        // Duplo filtro: tenant + documento. Impede remoção cross-tenant por
        // erro de rota (ex.: mesmo documentId existir em tenants diferentes).
        var filter = MatchTenantAndDocument(tenantId, documentId);
        await _client
            .DeleteAsync(CollectionName, filter, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<VectorSearchHit>> SearchAsync(
        TenantId tenantId,
        ReadOnlyMemory<float> queryEmbedding,
        int topK,
        double minScore,
        IReadOnlyCollection<Guid>? documentScope,
        CancellationToken cancellationToken = default
    )
    {
        if (topK <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(topK), "topK must be positive.");
        }

        await EnsureCollectionAsync(cancellationToken).ConfigureAwait(false);

        var filter = BuildSearchFilter(tenantId, documentScope);

        var results = await _client
            .SearchAsync(
                CollectionName,
                queryEmbedding.ToArray(),
                filter: filter,
                limit: (ulong)topK,
                scoreThreshold: (float)minScore,
                payloadSelector: true,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        var hits = new List<VectorSearchHit>(results.Count);
        foreach (var scored in results)
        {
            var payload = scored.Payload;
            if (!payload.TryGetValue("document_id", out var docIdValue))
            {
                continue;
            }
            if (!Guid.TryParse(docIdValue.StringValue, out var docId))
            {
                continue;
            }

            var chunkIndex = payload.TryGetValue("chunk_index", out var idxValue)
                ? (int)idxValue.IntegerValue
                : 0;
            var chunkText = payload.TryGetValue("chunk_text", out var textValue)
                ? textValue.StringValue
                : string.Empty;

            hits.Add(new VectorSearchHit(docId, chunkIndex, chunkText, scored.Score));
        }

        return hits;
    }

    private static Filter BuildSearchFilter(
        TenantId tenantId,
        IReadOnlyCollection<Guid>? documentScope
    )
    {
        var filter = new Filter
        {
            Must =
            {
                new Condition
                {
                    Field = new FieldCondition
                    {
                        Key = "tenant_id",
                        Match = new Match { Keyword = tenantId.Value.ToString() },
                    },
                },
            },
        };

        if (documentScope is { Count: > 0 })
        {
            // Scope multi-doc: Should (OR) com uma condição por documento.
            // Mantemos o filtro simples — para escopos muito grandes, poste
            // um filtro adicional em memória após a busca.
            var shouldFilter = new Filter();
            foreach (var docId in documentScope)
            {
                shouldFilter.Should.Add(
                    new Condition
                    {
                        Field = new FieldCondition
                        {
                            Key = "document_id",
                            Match = new Match { Keyword = docId.ToString() },
                        },
                    }
                );
            }
            filter.Must.Add(new Condition { Filter = shouldFilter });
        }

        return filter;
    }

    private static Filter MatchTenantAndDocument(TenantId tenantId, Guid documentId) =>
        new()
        {
            Must =
            {
                new Condition
                {
                    Field = new FieldCondition
                    {
                        Key = "tenant_id",
                        Match = new Match { Keyword = tenantId.Value.ToString() },
                    },
                },
                new Condition
                {
                    Field = new FieldCondition
                    {
                        Key = "document_id",
                        Match = new Match { Keyword = documentId.ToString() },
                    },
                },
            },
        };

    private async Task EnsureCollectionAsync(CancellationToken ct)
    {
        if (_collectionChecked)
        {
            return;
        }

        var exists = await _client.CollectionExistsAsync(CollectionName, ct).ConfigureAwait(false);
        if (!exists)
        {
            _log.LogInformation("Creating Qdrant collection {Collection}.", CollectionName);
            await _client
                .CreateCollectionAsync(
                    CollectionName,
                    new VectorParams { Size = VectorSize, Distance = Distance.Cosine },
                    cancellationToken: ct
                )
                .ConfigureAwait(false);

            // Índices de payload aceleram filtros por tenant/documento.
            await _client
                .CreatePayloadIndexAsync(
                    CollectionName,
                    "tenant_id",
                    PayloadSchemaType.Keyword,
                    cancellationToken: ct
                )
                .ConfigureAwait(false);
            await _client
                .CreatePayloadIndexAsync(
                    CollectionName,
                    "document_id",
                    PayloadSchemaType.Keyword,
                    cancellationToken: ct
                )
                .ConfigureAwait(false);
        }

        _collectionChecked = true;
    }

    /// <summary>UUIDv5-ish determinístico a partir de document + chunk index.</summary>
    private static string BuildPointId(Guid documentId, int chunkIndex)
    {
        Span<byte> bytes = stackalloc byte[20];
        documentId.TryWriteBytes(bytes[..16]);
        BitConverter.TryWriteBytes(bytes[16..], chunkIndex);

        Span<byte> hash = stackalloc byte[32];
        System.Security.Cryptography.SHA256.HashData(bytes, hash);

        // Converte os primeiros 16 bytes do SHA-256 em GUID.
        return new Guid(hash[..16]).ToString();
    }
}
