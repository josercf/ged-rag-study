using DocMind.Domain.Common;
using DocMind.Domain.Tenancy;

namespace DocMind.Domain.Labels;

/// <summary>
/// Label arbitrária do tenant (ex.: "contrato", "fatura", "jurídico").
/// Unicidade por <c>(tenant_id, name)</c> — mesmo nome em tenants diferentes é OK.
/// </summary>
public sealed class Label : Entity<Guid>
{
    public TenantId TenantId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Color { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private Label() { }

    public static Label Create(
        TenantId tenantId,
        string name,
        string? color = null,
        TimeProvider? clock = null
    )
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Label name is required.", nameof(name));
        }

        var trimmed = name.Trim();
        if (trimmed.Length > 64)
        {
            throw new ArgumentException("Label name cannot exceed 64 chars.", nameof(name));
        }

        return new Label
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            Name = trimmed.ToLowerInvariant(),
            Color = color,
            CreatedAt = (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime,
        };
    }
}
