using DocMind.Application.Graph;
using DocMind.Domain.Tenancy;
using Microsoft.Extensions.Logging;
using Neo4j.Driver;

namespace DocMind.Infrastructure.Graph;

/// <summary>
/// Repositório de grafo sobre Neo4j Community. Isolamento multi-tenant por
/// nó âncora <c>(:Tenant)</c> mais propriedade <c>tenantId</c> em Label/Topic
/// (ADR-0006). Cada query Cypher começa por ancorar o tenant — auditoria
/// visual é parte do controle.
/// </summary>
internal sealed class Neo4jGraphRepository : IGraphRepository
{
    private readonly IDriver _driver;
    private readonly ILogger<Neo4jGraphRepository> _log;
    private bool _constraintsEnsured;

    public Neo4jGraphRepository(IDriver driver, ILogger<Neo4jGraphRepository> log)
    {
        _driver = driver;
        _log = log;
    }

    public async Task EnsureTenantAsync(
        TenantId tenantId,
        CancellationToken cancellationToken = default
    )
    {
        await EnsureConstraintsAsync(cancellationToken).ConfigureAwait(false);
        await using var session = _driver.AsyncSession();
        await session
            .ExecuteWriteAsync(
                async tx =>
                {
                    await tx.RunAsync(
                        "MERGE (:Tenant {id: $tenantId})",
                        new { tenantId = tenantId.Value.ToString() }
                    ).ConfigureAwait(false);
                    return 0;
                }
            )
            .ConfigureAwait(false);
    }

    public async Task IndexDocumentAsync(
        TenantId tenantId,
        Guid documentId,
        string title,
        IReadOnlyList<GraphLabelAssignment> labels,
        IReadOnlyList<string> topics,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(topics);

        await EnsureConstraintsAsync(cancellationToken).ConfigureAwait(false);

        var tenantParam = tenantId.Value.ToString();
        var docParam = documentId.ToString();
        var now = DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture);

        await using var session = _driver.AsyncSession();
        await session
            .ExecuteWriteAsync(
                async tx =>
                {
                    // 1. Garante Tenant + Document + relacionamento OWNS
                    await tx.RunAsync(
                        @"MERGE (t:Tenant {id: $tenantId})
                          MERGE (d:Document {id: $docId})
                          ON CREATE SET d.createdAt = $now
                          SET d.title = $title
                          MERGE (t)-[:OWNS]->(d)",
                        new
                        {
                            tenantId = tenantParam,
                            docId = docParam,
                            title,
                            now,
                        }
                    ).ConfigureAwait(false);

                    // 2. Reset dos HAS_LABEL para evitar acumular após reindex
                    await tx.RunAsync(
                        @"MATCH (t:Tenant {id: $tenantId})-[:OWNS]->(d:Document {id: $docId})
                              -[r:HAS_LABEL]->(:Label {tenantId: $tenantId})
                          DELETE r",
                        new { tenantId = tenantParam, docId = docParam }
                    ).ConfigureAwait(false);

                    foreach (var label in labels)
                    {
                        var normalized = label.Name.Trim().ToLowerInvariant();
                        if (normalized.Length == 0)
                        {
                            continue;
                        }
                        await tx.RunAsync(
                            @"MATCH (d:Document {id: $docId})
                              WHERE EXISTS { (:Tenant {id: $tenantId})-[:OWNS]->(d) }
                              MERGE (l:Label {name: $name, tenantId: $tenantId})
                              MERGE (d)-[r:HAS_LABEL]->(l)
                              SET r.confidence = $confidence",
                            new
                            {
                                tenantId = tenantParam,
                                docId = docParam,
                                name = normalized,
                                confidence = label.Confidence,
                            }
                        ).ConfigureAwait(false);
                    }

                    // 3. Reset dos MENTIONS e recria
                    await tx.RunAsync(
                        @"MATCH (t:Tenant {id: $tenantId})-[:OWNS]->(d:Document {id: $docId})
                              -[r:MENTIONS]->(:Topic {tenantId: $tenantId})
                          DELETE r",
                        new { tenantId = tenantParam, docId = docParam }
                    ).ConfigureAwait(false);

                    foreach (var topic in topics)
                    {
                        var normalized = topic.Trim();
                        if (normalized.Length == 0)
                        {
                            continue;
                        }
                        await tx.RunAsync(
                            @"MATCH (d:Document {id: $docId})
                              WHERE EXISTS { (:Tenant {id: $tenantId})-[:OWNS]->(d) }
                              MERGE (top:Topic {name: $name, tenantId: $tenantId})
                              MERGE (d)-[:MENTIONS]->(top)",
                            new
                            {
                                tenantId = tenantParam,
                                docId = docParam,
                                name = normalized,
                            }
                        ).ConfigureAwait(false);
                    }

                    return 0;
                }
            )
            .ConfigureAwait(false);
    }

    public async Task RemoveDocumentAsync(
        TenantId tenantId,
        Guid documentId,
        CancellationToken cancellationToken = default
    )
    {
        await EnsureConstraintsAsync(cancellationToken).ConfigureAwait(false);
        await using var session = _driver.AsyncSession();
        await session
            .ExecuteWriteAsync(
                async tx =>
                {
                    // DETACH DELETE só no documento do tenant informado —
                    // não toca em documentos de outros tenants mesmo com id igual.
                    await tx.RunAsync(
                        @"MATCH (:Tenant {id: $tenantId})-[:OWNS]->(d:Document {id: $docId})
                          DETACH DELETE d",
                        new { tenantId = tenantId.Value.ToString(), docId = documentId.ToString() }
                    ).ConfigureAwait(false);
                    return 0;
                }
            )
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<GraphDocumentSummary>> FindRelatedAsync(
        TenantId tenantId,
        Guid documentId,
        int limit,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        await EnsureConstraintsAsync(cancellationToken).ConfigureAwait(false);

        await using var session = _driver.AsyncSession();
        return await session
            .ExecuteReadAsync(
                async tx =>
                {
                    var cursor = await tx.RunAsync(
                        @"MATCH (t:Tenant {id: $tenantId})-[:OWNS]->(source:Document {id: $docId})
                          MATCH (t)-[:OWNS]->(other:Document)
                          WHERE other.id <> source.id
                          OPTIONAL MATCH (source)-[rel:RELATED_TO]->(other)
                          OPTIONAL MATCH (source)-[:HAS_LABEL]->(shared:Label {tenantId: $tenantId})
                                        <-[:HAS_LABEL]-(other)
                          WITH other, rel, count(shared) AS sharedLabels
                          WHERE rel IS NOT NULL OR sharedLabels > 0
                          RETURN other.id AS id, other.title AS title,
                                 coalesce(rel.similarity, 0.0) + (sharedLabels * 0.1) AS score
                          ORDER BY score DESC
                          LIMIT $limit",
                        new
                        {
                            tenantId = tenantId.Value.ToString(),
                            docId = documentId.ToString(),
                            limit = (long)limit,
                        }
                    ).ConfigureAwait(false);
                    return await ReadSummariesAsync(cursor).ConfigureAwait(false);
                }
            )
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<GraphDocumentSummary>> FindDocumentsByLabelAsync(
        TenantId tenantId,
        string labelName,
        int limit,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(labelName);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        await EnsureConstraintsAsync(cancellationToken).ConfigureAwait(false);

        await using var session = _driver.AsyncSession();
        return await session
            .ExecuteReadAsync(
                async tx =>
                {
                    var cursor = await tx.RunAsync(
                        @"MATCH (:Tenant {id: $tenantId})-[:OWNS]->(d:Document)
                                -[:HAS_LABEL]->(l:Label {name: $name, tenantId: $tenantId})
                          RETURN d.id AS id, d.title AS title, 1.0 AS score
                          ORDER BY d.createdAt DESC
                          LIMIT $limit",
                        new
                        {
                            tenantId = tenantId.Value.ToString(),
                            name = labelName.Trim().ToLowerInvariant(),
                            limit = (long)limit,
                        }
                    ).ConfigureAwait(false);
                    return await ReadSummariesAsync(cursor).ConfigureAwait(false);
                }
            )
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<GraphTopic>> ListTenantTopicsAsync(
        TenantId tenantId,
        int limit,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        await EnsureConstraintsAsync(cancellationToken).ConfigureAwait(false);

        await using var session = _driver.AsyncSession();
        return await session
            .ExecuteReadAsync(
                async tx =>
                {
                    var cursor = await tx.RunAsync(
                        @"MATCH (:Tenant {id: $tenantId})-[:OWNS]->(:Document)
                                -[:MENTIONS]->(t:Topic {tenantId: $tenantId})
                          RETURN t.name AS name, count(*) AS mentions
                          ORDER BY mentions DESC
                          LIMIT $limit",
                        new { tenantId = tenantId.Value.ToString(), limit = (long)limit }
                    ).ConfigureAwait(false);

                    var result = new List<GraphTopic>();
                    await foreach (var record in cursor)
                    {
                        result.Add(
                            new GraphTopic(
                                record["name"].As<string>(),
                                (int)record["mentions"].As<long>()
                            )
                        );
                    }
                    return (IReadOnlyList<GraphTopic>)result;
                }
            )
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<string>> ListDocumentTopicsAsync(
        TenantId tenantId,
        Guid documentId,
        CancellationToken cancellationToken = default
    )
    {
        await EnsureConstraintsAsync(cancellationToken).ConfigureAwait(false);

        await using var session = _driver.AsyncSession();
        return await session
            .ExecuteReadAsync(
                async tx =>
                {
                    var cursor = await tx.RunAsync(
                        @"MATCH (:Tenant {id: $tenantId})-[:OWNS]->(d:Document {id: $docId})
                                -[:MENTIONS]->(t:Topic {tenantId: $tenantId})
                          RETURN t.name AS name
                          ORDER BY t.name",
                        new
                        {
                            tenantId = tenantId.Value.ToString(),
                            docId = documentId.ToString(),
                        }
                    ).ConfigureAwait(false);

                    var topics = new List<string>();
                    await foreach (var record in cursor)
                    {
                        topics.Add(record["name"].As<string>());
                    }
                    return (IReadOnlyList<string>)topics;
                }
            )
            .ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<GraphDocumentSummary>> ReadSummariesAsync(
        IResultCursor cursor
    )
    {
        var result = new List<GraphDocumentSummary>();
        await foreach (var record in cursor)
        {
            var id = Guid.Parse(record["id"].As<string>());
            var title = record["title"].As<string>() ?? "(untitled)";
            var score = record["score"].As<double>();
            result.Add(new GraphDocumentSummary(id, title, score));
        }
        return result;
    }

    private async Task EnsureConstraintsAsync(CancellationToken ct)
    {
        if (_constraintsEnsured)
        {
            return;
        }

        await using var session = _driver.AsyncSession();
        await session
            .ExecuteWriteAsync(
                async tx =>
                {
                    await tx.RunAsync(
                        "CREATE CONSTRAINT tenant_id_unique IF NOT EXISTS "
                            + "FOR (t:Tenant) REQUIRE t.id IS UNIQUE"
                    ).ConfigureAwait(false);
                    await tx.RunAsync(
                        "CREATE CONSTRAINT document_id_unique IF NOT EXISTS "
                            + "FOR (d:Document) REQUIRE d.id IS UNIQUE"
                    ).ConfigureAwait(false);
                    await tx.RunAsync(
                        "CREATE CONSTRAINT label_tenant_name_unique IF NOT EXISTS "
                            + "FOR (l:Label) REQUIRE (l.tenantId, l.name) IS UNIQUE"
                    ).ConfigureAwait(false);
                    await tx.RunAsync(
                        "CREATE CONSTRAINT topic_tenant_name_unique IF NOT EXISTS "
                            + "FOR (t:Topic) REQUIRE (t.tenantId, t.name) IS UNIQUE"
                    ).ConfigureAwait(false);
                    return 0;
                }
            )
            .ConfigureAwait(false);

        _constraintsEnsured = true;
        _log.LogInformation("Neo4j constraints ensured.");
    }
}
