using DocMind.Application.Tenancy;
using DocMind.Domain.Tenancy;

namespace DocMind.Worker.Consumers;

public interface IWorkerTenantContext : ICurrentTenant
{
    void Assign(TenantId tenantId);
}

/// <summary>
/// Implementação do contexto de tenant para o worker. Como não há HttpContext,
/// o tenant é setado manualmente pelo consumer antes de qualquer operação
/// que toque dados. Scoped → uma instância por mensagem (MassTransit cria
/// scope por message).
/// </summary>
internal sealed class WorkerTenantContext : IWorkerTenantContext
{
    public TenantId? TenantId { get; private set; }
    public bool IsAuthenticated => TenantId is not null;

    public TenantId Require() =>
        TenantId
        ?? throw new InvalidOperationException(
            "No tenant set on worker context. Consumer must Assign() before DB/storage calls."
        );

    public void Assign(TenantId tenantId)
    {
        if (TenantId is not null && TenantId != tenantId)
        {
            throw new InvalidOperationException(
                "Tenant already set on this scope — cannot change mid-message."
            );
        }
        TenantId = tenantId;
    }
}
