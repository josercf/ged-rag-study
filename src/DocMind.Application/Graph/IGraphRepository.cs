using DocMind.Domain.Tenancy;

namespace DocMind.Application.Graph;

/// <summary>
/// Porta para o grafo de relações (Neo4j). Todas as operações são
/// escopadas ao tenant corrente — implementações são obrigadas a ancorar
/// em <c>MATCH (:Tenant {id: $tenantId})</c> ou filtrar por propriedade
/// <c>tenantId</c> em Label/Topic. Queries Cypher sem essa âncora são
/// bug de segurança (AUTZ-05).
/// </summary>
public interface IGraphRepository
{
    /// <summary>Cria o nó <c>(:Tenant)</c> se não existir. Idempotente.</summary>
    Task EnsureTenantAsync(TenantId tenantId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cria/atualiza o nó <c>(:Document)</c> e seus relacionamentos com
    /// labels e tópicos. Reindexar é idempotente — não duplica relacionamentos.
    /// Labels e tópicos podem vir vazios (classificação ainda não implementada).
    /// </summary>
    Task IndexDocumentAsync(
        TenantId tenantId,
        Guid documentId,
        string title,
        IReadOnlyList<GraphLabelAssignment> labels,
        IReadOnlyList<string> topics,
        CancellationToken cancellationToken = default
    );

    /// <summary>Remove o documento e seus relacionamentos. Seguro para docs inexistentes.</summary>
    Task RemoveDocumentAsync(
        TenantId tenantId,
        Guid documentId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Documentos relacionados ao informado. Combina <c>RELATED_TO</c> direto
    /// e labels compartilhadas para cobrir o caso onde a similaridade
    /// vetorial ainda não foi calculada.
    /// </summary>
    Task<IReadOnlyList<GraphDocumentSummary>> FindRelatedAsync(
        TenantId tenantId,
        Guid documentId,
        int limit,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<GraphDocumentSummary>> FindDocumentsByLabelAsync(
        TenantId tenantId,
        string labelName,
        int limit,
        CancellationToken cancellationToken = default
    );

    /// <summary>Tópicos mais mencionados pelo tenant, em ordem decrescente de contagem.</summary>
    Task<IReadOnlyList<GraphTopic>> ListTenantTopicsAsync(
        TenantId tenantId,
        int limit,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Lista os tópicos mencionados por um documento específico. Âncora
    /// <c>:Tenant</c> obrigatória — documento de outro tenant retorna vazio.
    /// </summary>
    Task<IReadOnlyList<string>> ListDocumentTopicsAsync(
        TenantId tenantId,
        Guid documentId,
        CancellationToken cancellationToken = default
    );
}

public sealed record GraphLabelAssignment(string Name, double Confidence);

public sealed record GraphDocumentSummary(Guid DocumentId, string Title, double Score);

public sealed record GraphTopic(string Name, int MentionCount);
