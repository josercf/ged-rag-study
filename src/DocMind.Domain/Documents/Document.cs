using DocMind.Domain.Common;
using DocMind.Domain.Tenancy;

namespace DocMind.Domain.Documents;

/// <summary>
/// Aggregate root: um documento do tenant, com ciclo de vida gerenciado.
/// Construção via <see cref="Upload"/> garante invariantes do momento de criação.
/// Transições de estado passam por métodos que validam o estado anterior e
/// emitem eventos de domínio consumidos pela infraestrutura.
/// </summary>
public sealed class Document : Entity<Guid>
{
    public TenantId TenantId { get; private set; }
    public string Filename { get; private set; } = null!;
    public string MimeType { get; private set; } = null!;
    public long SizeBytes { get; private set; }
    public FileHash Hash { get; private set; }
    public StorageKey StorageKey { get; private set; }
    public DocumentStatus Status { get; private set; }
    public string? FailureReason { get; private set; }

    /// <summary>
    /// Resumo gerado pelo classificador (Gemma). Populado após a etapa
    /// Classifying. Opcional — se o modelo não retornar, permanece null.
    /// </summary>
    public string? Summary { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    // EF Core
    private Document() { }

    public static Document Upload(
        TenantId tenantId,
        string filename,
        string mimeType,
        long sizeBytes,
        FileHash hash,
        TimeProvider? clock = null
    )
    {
        if (string.IsNullOrWhiteSpace(filename))
        {
            throw new ArgumentException("Filename is required.", nameof(filename));
        }

        if (string.IsNullOrWhiteSpace(mimeType))
        {
            throw new ArgumentException("MimeType is required.", nameof(mimeType));
        }

        if (sizeBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(sizeBytes),
                "SizeBytes must be positive."
            );
        }

        var now = (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime;
        var id = Guid.CreateVersion7();

        var doc = new Document
        {
            Id = id,
            TenantId = tenantId,
            Filename = filename,
            MimeType = mimeType,
            SizeBytes = sizeBytes,
            Hash = hash,
            StorageKey = StorageKey.For(tenantId, id),
            Status = DocumentStatus.Received,
            CreatedAt = now,
            UpdatedAt = now,
        };

        doc.Raise(new DocumentUploaded(id, tenantId, hash, sizeBytes, now));
        return doc;
    }

    public void TransitionTo(DocumentStatus next, TimeProvider? clock = null)
    {
        if (!IsValidTransition(Status, next))
        {
            throw new InvalidOperationException(
                $"Invalid status transition: {Status} → {next}."
            );
        }

        Status = next;
        UpdatedAt = (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime;

        if (next == DocumentStatus.Processed)
        {
            Raise(new DocumentProcessed(Id, TenantId, UpdatedAt));
        }
    }

    /// <summary>
    /// Anota o resumo produzido pela classificação. Aceita null/vazio
    /// como "classificador não gerou resumo" — neste caso limpa o campo.
    /// Só faz sentido ser chamado quando o documento está em Classifying
    /// ou posterior; chamadas antes disso lançam.
    /// </summary>
    public void AssignSummary(string? summary, TimeProvider? clock = null)
    {
        if (Status is DocumentStatus.Received or DocumentStatus.Extracting)
        {
            throw new InvalidOperationException(
                $"Cannot assign summary before classification (status={Status})."
            );
        }

        var trimmed = string.IsNullOrWhiteSpace(summary) ? null : summary.Trim();
        Summary = trimmed;
        UpdatedAt = (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime;
    }

    public void Fail(string reason, TimeProvider? clock = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("Reason is required.", nameof(reason));
        }

        if (Status == DocumentStatus.Processed)
        {
            throw new InvalidOperationException(
                "Cannot fail a document that was already Processed."
            );
        }

        Status = DocumentStatus.Failed;
        FailureReason = reason;
        UpdatedAt = (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime;

        Raise(new DocumentFailed(Id, TenantId, reason, UpdatedAt));
    }

    private static bool IsValidTransition(DocumentStatus from, DocumentStatus to) =>
        (from, to) switch
        {
            (DocumentStatus.Received, DocumentStatus.Extracting) => true,
            (DocumentStatus.Extracting, DocumentStatus.Embedding) => true,
            (DocumentStatus.Embedding, DocumentStatus.Classifying) => true,
            (DocumentStatus.Classifying, DocumentStatus.Processed) => true,
            _ => false,
        };
}
