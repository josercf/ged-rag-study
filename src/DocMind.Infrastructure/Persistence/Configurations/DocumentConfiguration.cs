using DocMind.Domain.Documents;
using DocMind.Domain.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocMind.Infrastructure.Persistence.Configurations;

internal sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("documents");
        builder.HasKey(d => d.Id);

        builder
            .Property(d => d.TenantId)
            .HasColumnName("tenant_id")
            .HasConversion(v => v.Value, v => new TenantId(v))
            .IsRequired();

        builder.Property(d => d.Filename).HasColumnName("filename").HasMaxLength(512).IsRequired();

        builder.Property(d => d.MimeType).HasColumnName("mime_type").HasMaxLength(128).IsRequired();

        builder.Property(d => d.SizeBytes).HasColumnName("size_bytes").IsRequired();

        builder
            .Property(d => d.Hash)
            .HasColumnName("hash_sha256")
            .HasMaxLength(64)
            .HasConversion(v => v.Value, v => new FileHash(v))
            .IsRequired();

        builder
            .Property(d => d.StorageKey)
            .HasColumnName("storage_key")
            .HasMaxLength(256)
            .HasConversion(v => v.Value, v => DeserializeStorageKey(v))
            .IsRequired();

        builder
            .Property(d => d.Status)
            .HasColumnName("status")
            .HasConversion<int>()
            .IsRequired();

        builder.Property(d => d.FailureReason).HasColumnName("failure_reason").HasMaxLength(2000);

        builder.Property(d => d.Summary).HasColumnName("summary").HasMaxLength(2000);

        builder.Property(d => d.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.Property(d => d.UpdatedAt).HasColumnName("updated_at").IsRequired();

        builder.Ignore(d => d.DomainEvents);

        builder.HasIndex(d => new { d.TenantId, d.Status }).HasDatabaseName("ix_documents_tenant_status");

        builder
            .HasIndex(d => new { d.TenantId, d.Hash })
            .IsUnique()
            .HasDatabaseName("ux_documents_tenant_hash");
    }

    // O StorageKey é construído via factory — replicamos o formato diretamente
    // na leitura. Contrato garantido por testes (StorageKeyTests).
    private static StorageKey DeserializeStorageKey(string raw)
    {
        var slash = raw.IndexOf('/', StringComparison.Ordinal);
        if (slash < 0 || !raw.StartsWith("tenant-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Malformed storage key in DB: {raw}");
        }

        var tenantPart = raw.AsSpan(7, slash - 7);
        var docPart = raw[(slash + 1)..];
        return StorageKey.For(new TenantId(Guid.Parse(tenantPart)), Guid.Parse(docPart));
    }
}
