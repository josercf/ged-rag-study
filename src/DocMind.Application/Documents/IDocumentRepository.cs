using DocMind.Domain.Documents;
using DocMind.Domain.Tenancy;

namespace DocMind.Application.Documents;

/// <summary>
/// Porta para persistência de documentos. A implementação em Infrastructure é
/// responsável por aplicar o filtro de tenant via session variable
/// (<c>SET app.tenant_id</c>) que dispara as políticas de RLS no PostgreSQL
/// (AUTZ-02/03). Nenhum método aqui recebe tenantId explicitamente — o tenant
/// sempre vem do <c>ICurrentTenant</c> no escopo da requisição.
/// </summary>
public interface IDocumentRepository
{
    void Add(Document document);

    Task<Document?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Document?> FindByHashAsync(FileHash hash, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Document>> ListAsync(CancellationToken cancellationToken = default);
}
