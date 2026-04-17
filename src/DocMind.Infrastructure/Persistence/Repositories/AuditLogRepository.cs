using DocMind.Application.Auditing;
using DocMind.Domain.Auditing;

namespace DocMind.Infrastructure.Persistence.Repositories;

internal sealed class AuditLogRepository : IAuditLogRepository
{
    private readonly DocMindDbContext _db;

    public AuditLogRepository(DocMindDbContext db)
    {
        _db = db;
    }

    public void Add(AuditEntry entry) => _db.AuditEntries.Add(entry);
}
