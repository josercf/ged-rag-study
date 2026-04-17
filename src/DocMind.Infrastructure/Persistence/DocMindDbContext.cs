using DocMind.Domain.Auditing;
using DocMind.Domain.Documents;
using DocMind.Domain.Labels;
using Microsoft.EntityFrameworkCore;

namespace DocMind.Infrastructure.Persistence;

public sealed class DocMindDbContext : DbContext
{
    public DocMindDbContext(DbContextOptions<DocMindDbContext> options)
        : base(options) { }

    public DbSet<Document> Documents => Set<Document>();
    public DbSet<Label> Labels => Set<Label>();
    public DbSet<DocumentLabel> DocumentLabels => Set<DocumentLabel>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("docmind");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DocMindDbContext).Assembly);
    }
}
