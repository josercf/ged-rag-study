using DocMind.Domain.Labels;
using DocMind.Domain.Tenancy;

namespace DocMind.Application.Documents;

public interface ILabelRepository
{
    /// <summary>
    /// Obtém a label com o nome informado no tenant corrente, criando-a se
    /// não existir. Nome é normalizado (trim + lowercase) pelo domínio.
    /// Idempotente — útil no classificador, que trata label como valor e não
    /// quer gerenciar duplicatas.
    /// </summary>
    Task<Label> GetOrCreateAsync(
        TenantId tenantId,
        string name,
        CancellationToken cancellationToken = default
    );

    void AddDocumentLabel(DocumentLabel assignment);
}
