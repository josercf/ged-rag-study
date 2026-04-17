using DocMind.Domain.Tenancy;

namespace DocMind.Application.Tenancy;

/// <summary>
/// Acessor do tenant da requisição corrente. A implementação extrai o valor do
/// claim <c>tenant_id</c> do JWT — nunca do corpo, query string ou rota, evitando
/// que o cliente forje o tenant (AUTZ-01 em security-requirements.md).
/// </summary>
public interface ICurrentTenant
{
    /// <summary>Identificador do tenant atual, se autenticado.</summary>
    TenantId? TenantId { get; }

    /// <summary>True se a requisição está autenticada e o tenant foi resolvido.</summary>
    bool IsAuthenticated { get; }

    /// <summary>
    /// Retorna o tenant corrente ou lança se não estiver autenticado.
    /// Use em caminhos onde a autenticação já é garantida por filtros.
    /// </summary>
    TenantId Require();
}
