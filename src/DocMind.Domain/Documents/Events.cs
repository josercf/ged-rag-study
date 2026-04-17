using DocMind.Domain.Common;
using DocMind.Domain.Tenancy;

namespace DocMind.Domain.Documents;

public sealed record DocumentUploaded(
    Guid DocumentId,
    TenantId TenantId,
    FileHash Hash,
    long SizeBytes,
    DateTime OccurredAt
) : IDomainEvent;

public sealed record DocumentProcessed(Guid DocumentId, TenantId TenantId, DateTime OccurredAt)
    : IDomainEvent;

public sealed record DocumentFailed(
    Guid DocumentId,
    TenantId TenantId,
    string Reason,
    DateTime OccurredAt
) : IDomainEvent;
