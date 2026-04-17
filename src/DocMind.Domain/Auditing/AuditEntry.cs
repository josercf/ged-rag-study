using DocMind.Domain.Tenancy;

namespace DocMind.Domain.Auditing;

/// <summary>
/// Registro imutável de auditoria. Criado sempre junto de ações que mudam estado
/// (AUD-01). Retido por 365 dias (AUD-02). Metadata é JSON livre para contexto
/// adicional — jamais conteúdo sensível (AUD-03).
/// </summary>
public sealed class AuditEntry
{
    public Guid Id { get; private set; }
    public TenantId TenantId { get; private set; }
    public Guid ActorId { get; private set; }
    public string Action { get; private set; } = null!;
    public string ResourceType { get; private set; } = null!;
    public string ResourceId { get; private set; } = null!;
    public string? Metadata { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private AuditEntry() { }

    public static AuditEntry Record(
        TenantId tenantId,
        Guid actorId,
        string action,
        string resourceType,
        string resourceId,
        string? metadata = null,
        TimeProvider? clock = null
    )
    {
        if (string.IsNullOrWhiteSpace(action))
        {
            throw new ArgumentException("Action is required.", nameof(action));
        }

        if (string.IsNullOrWhiteSpace(resourceType))
        {
            throw new ArgumentException("ResourceType is required.", nameof(resourceType));
        }

        if (string.IsNullOrWhiteSpace(resourceId))
        {
            throw new ArgumentException("ResourceId is required.", nameof(resourceId));
        }

        return new AuditEntry
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            ActorId = actorId,
            Action = action,
            ResourceType = resourceType,
            ResourceId = resourceId,
            Metadata = metadata,
            CreatedAt = (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime,
        };
    }
}
