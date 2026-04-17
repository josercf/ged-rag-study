using DocMind.Domain.Tenancy;

namespace DocMind.Domain.Documents;

/// <summary>
/// Chave do objeto no MinIO no formato <c>tenant-{tenantId}/{documentId}</c>.
/// Por construção, impossível gerar chave fora do bucket do tenant corrente
/// (AUTZ-06).
/// </summary>
public readonly record struct StorageKey
{
    public string Value { get; }

    private StorageKey(string value)
    {
        Value = value;
    }

    public static StorageKey For(TenantId tenant, Guid documentId)
    {
        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("DocumentId cannot be empty.", nameof(documentId));
        }

        return new StorageKey($"tenant-{tenant.Value}/{documentId}");
    }

    public static string BucketName(TenantId tenant) => $"tenant-{tenant.Value}";

    public override string ToString() => Value;
}
