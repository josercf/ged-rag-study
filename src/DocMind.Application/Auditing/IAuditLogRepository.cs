using DocMind.Domain.Auditing;

namespace DocMind.Application.Auditing;

public interface IAuditLogRepository
{
    void Add(AuditEntry entry);
}
