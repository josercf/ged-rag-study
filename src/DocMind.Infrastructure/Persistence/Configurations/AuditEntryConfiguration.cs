using DocMind.Domain.Auditing;
using DocMind.Domain.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocMind.Infrastructure.Persistence.Configurations;

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("audit_log");
        builder.HasKey(a => a.Id);

        builder
            .Property(a => a.TenantId)
            .HasColumnName("tenant_id")
            .HasConversion(v => v.Value, v => new TenantId(v))
            .IsRequired();

        builder.Property(a => a.ActorId).HasColumnName("actor_id").IsRequired();
        builder.Property(a => a.Action).HasColumnName("action").HasMaxLength(64).IsRequired();

        builder
            .Property(a => a.ResourceType)
            .HasColumnName("resource_type")
            .HasMaxLength(64)
            .IsRequired();

        builder
            .Property(a => a.ResourceId)
            .HasColumnName("resource_id")
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(a => a.Metadata).HasColumnName("metadata").HasColumnType("jsonb");

        builder.Property(a => a.CreatedAt).HasColumnName("created_at").IsRequired();

        builder
            .HasIndex(a => new { a.TenantId, a.CreatedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_audit_log_tenant_created");
    }
}
