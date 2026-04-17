using DocMind.Application.Documents;
using DocMind.Domain.Labels;
using DocMind.Domain.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace DocMind.Infrastructure.Persistence.Repositories;

internal sealed class LabelRepository : ILabelRepository
{
    private readonly DocMindDbContext _db;

    public LabelRepository(DocMindDbContext db)
    {
        _db = db;
    }

    public async Task<Label> GetOrCreateAsync(
        TenantId tenantId,
        string name,
        CancellationToken cancellationToken = default
    )
    {
        var normalized = name.Trim().ToLowerInvariant();
        var existing = await _db
            .Labels.FirstOrDefaultAsync(l => l.Name == normalized, cancellationToken)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        var created = Label.Create(tenantId, normalized);
        _db.Labels.Add(created);
        return created;
    }

    public void AddDocumentLabel(DocumentLabel assignment) =>
        _db.DocumentLabels.Add(assignment);
}
