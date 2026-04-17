using DocMind.Domain.Labels;
using DocMind.Domain.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocMind.Infrastructure.Persistence.Configurations;

internal sealed class LabelConfiguration : IEntityTypeConfiguration<Label>
{
    public void Configure(EntityTypeBuilder<Label> builder)
    {
        builder.ToTable("labels");
        builder.HasKey(l => l.Id);

        builder
            .Property(l => l.TenantId)
            .HasColumnName("tenant_id")
            .HasConversion(v => v.Value, v => new TenantId(v))
            .IsRequired();

        builder.Property(l => l.Name).HasColumnName("name").HasMaxLength(64).IsRequired();
        builder.Property(l => l.Color).HasColumnName("color").HasMaxLength(16);
        builder.Property(l => l.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.Ignore(l => l.DomainEvents);

        builder
            .HasIndex(l => new { l.TenantId, l.Name })
            .IsUnique()
            .HasDatabaseName("ux_labels_tenant_name");
    }
}

internal sealed class DocumentLabelConfiguration : IEntityTypeConfiguration<DocumentLabel>
{
    public void Configure(EntityTypeBuilder<DocumentLabel> builder)
    {
        builder.ToTable("document_labels");
        builder.HasKey(dl => new { dl.DocumentId, dl.LabelId });

        builder
            .Property(dl => dl.TenantId)
            .HasColumnName("tenant_id")
            .HasConversion(v => v.Value, v => new TenantId(v))
            .IsRequired();

        builder.Property(dl => dl.DocumentId).HasColumnName("document_id").IsRequired();
        builder.Property(dl => dl.LabelId).HasColumnName("label_id").IsRequired();

        builder.Property(dl => dl.Confidence).HasColumnName("confidence").IsRequired();

        builder
            .Property(dl => dl.Source)
            .HasColumnName("source")
            .HasConversion<int>()
            .IsRequired();

        builder.Property(dl => dl.AssignedAt).HasColumnName("assigned_at").IsRequired();

        builder.HasIndex(dl => dl.TenantId).HasDatabaseName("ix_document_labels_tenant");
    }
}
