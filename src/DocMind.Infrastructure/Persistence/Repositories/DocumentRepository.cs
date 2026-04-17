using DocMind.Application.Documents;
using DocMind.Domain.Documents;
using Microsoft.EntityFrameworkCore;

namespace DocMind.Infrastructure.Persistence.Repositories;

internal sealed class DocumentRepository : IDocumentRepository
{
    private readonly DocMindDbContext _db;

    public DocumentRepository(DocMindDbContext db)
    {
        _db = db;
    }

    public void Add(Document document) => _db.Documents.Add(document);

    public Task<Document?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.Documents.FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

    public Task<Document?> FindByHashAsync(
        FileHash hash,
        CancellationToken cancellationToken = default
    ) => _db.Documents.FirstOrDefaultAsync(d => d.Hash == hash, cancellationToken);

    public async Task<IReadOnlyList<Document>> ListAsync(
        CancellationToken cancellationToken = default
    )
    {
        var docs = await _db
            .Documents.AsNoTracking()
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return docs;
    }

    public async Task<IReadOnlyList<DocumentLabelView>> GetLabelsAsync(
        Guid documentId,
        CancellationToken cancellationToken = default
    )
    {
        // Join via DocumentLabel → Label. RLS filtra por tenant nos dois lados.
        var views = await (
            from dl in _db.DocumentLabels.AsNoTracking()
            join l in _db.Labels.AsNoTracking() on dl.LabelId equals l.Id
            where dl.DocumentId == documentId
            orderby dl.Confidence descending
            select new DocumentLabelView(l.Name, dl.Confidence, dl.Source)
        )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return views;
    }
}
