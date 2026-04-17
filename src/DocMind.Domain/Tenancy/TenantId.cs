namespace DocMind.Domain.Tenancy;

/// <summary>
/// Identificador imutável de tenant. Construído a partir do claim <c>tenant_id</c>
/// do JWT (que equivale ao <c>sub</c> do usuário no Keycloak, pelo mapper configurado
/// em <c>infra/keycloak/realm-export.json</c>).
/// </summary>
public readonly record struct TenantId
{
    public Guid Value { get; }

    public TenantId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("TenantId cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public static TenantId Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new ArgumentException("TenantId cannot be null or whitespace.", nameof(raw));
        }

        if (!Guid.TryParse(raw, out var parsed))
        {
            throw new FormatException($"TenantId '{raw}' is not a valid GUID.");
        }

        return new TenantId(parsed);
    }

    public override string ToString() => Value.ToString();
}
