using DocMind.Application.Auditing;
using DocMind.Application.Persistence;
using DocMind.Application.Tenancy;
using DocMind.Domain.Auditing;
using DocMind.Domain.Documents;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DocMind.Application.Documents;

/// <summary>
/// Orquestra o upload de um documento:
///   1. Valida tamanho, MIME e magic bytes (UP-01/02)
///   2. Calcula SHA-256 (UP-04)
///   3. Recusa duplicata (409)
///   4. Envia para o storage (UP-05/07)
///   5. Persiste metadata + audit log em uma mesma transação
/// Em caso de falha na persistência após o upload, o binário é removido do
/// storage para evitar órfãos.
/// </summary>
public sealed class UploadDocumentHandler
{
    private readonly IDocumentRepository _documents;
    private readonly IStorageService _storage;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentTenant _currentTenant;
    private readonly IDocumentEventPublisher _publisher;
    private readonly UploadOptions _options;
    private readonly TimeProvider _clock;
    private readonly ILogger<UploadDocumentHandler> _log;

    public UploadDocumentHandler(
        IDocumentRepository documents,
        IStorageService storage,
        IAuditLogRepository audit,
        IUnitOfWork uow,
        ICurrentTenant currentTenant,
        IDocumentEventPublisher publisher,
        IOptions<UploadOptions> options,
        TimeProvider clock,
        ILogger<UploadDocumentHandler> log
    )
    {
        _documents = documents;
        _storage = storage;
        _audit = audit;
        _uow = uow;
        _currentTenant = currentTenant;
        _publisher = publisher;
        _options = options.Value;
        _clock = clock;
        _log = log;
    }

    public async Task<UploadDocumentResult> HandleAsync(
        UploadDocumentCommand command,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(command);

        var tenantId = _currentTenant.Require();

        if (command.SizeBytes <= 0)
        {
            throw new UploadRejectedException("Empty upload.");
        }

        if (command.SizeBytes > _options.MaxBytes)
        {
            throw new UploadRejectedException(
                $"File exceeds {_options.MaxBytes / (1024 * 1024)}MB limit."
            );
        }

        if (
            !string.Equals(
                command.ContentType,
                PdfContentGuard.ContentType,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            throw new UploadRejectedException("Only application/pdf is accepted.");
        }

        if (!await PdfContentGuard.LooksLikePdfAsync(command.Content, cancellationToken))
        {
            throw new UploadRejectedException("File content does not match PDF magic bytes.");
        }

        var filename = FilenameSanitizer.Sanitize(command.Filename);

        // 1. Hash streaming (stream seekable — rebobina ao final de FromStreamAsync)
        var hash = await FileHash.FromStreamAsync(command.Content, cancellationToken);
        command.Content.Position = 0;

        // 2. Dedup por hash (UP-04). RLS garante que só enxergamos docs do tenant.
        var existing = await _documents.FindByHashAsync(hash, cancellationToken);
        if (existing is not null)
        {
            _log.LogInformation(
                "Duplicate upload rejected: existing {DocumentId} hash {Hash}.",
                existing.Id,
                hash
            );
            throw new DuplicateDocumentException(existing.Id);
        }

        // 3. Cria agregado (gera StorageKey)
        var document = Document.Upload(
            tenantId,
            filename,
            command.ContentType,
            command.SizeBytes,
            hash,
            _clock
        );

        // 4. Upload binário — se falhar, não tocamos no DB
        await _storage.UploadAsync(
            document.StorageKey,
            command.Content,
            command.SizeBytes,
            command.ContentType,
            cancellationToken
        );

        // 5. Persistência + auditoria em uma mesma transação.
        try
        {
            _documents.Add(document);
            _audit.Add(
                AuditEntry.Record(
                    tenantId: tenantId,
                    actorId: tenantId.Value,
                    action: "document.upload",
                    resourceType: "document",
                    resourceId: document.Id.ToString(),
                    metadata: $"{{\"hash\":\"{hash}\",\"size\":{command.SizeBytes}}}",
                    clock: _clock
                )
            );
            await _uow.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Rollback do binário — evita órfão no MinIO se o DB caiu.
            await _storage.RemoveAsync(document.StorageKey, CancellationToken.None);
            throw;
        }

        // 6. Publica evento para o worker processar. Falha aqui é tratada como
        // warning — o documento já está persistido; um job de reconciliação
        // (fase futura) pode re-publicar se necessário.
        try
        {
            await _publisher.PublishUploadedAsync(
                new DocumentUploadedMessage(document.Id, tenantId.Value),
                cancellationToken
            );
        }
        catch (Exception ex)
        {
            _log.LogWarning(
                ex,
                "Failed to publish DocumentUploaded for {DocumentId}; document is saved "
                    + "but processing will not start until re-published.",
                document.Id
            );
        }

        return new UploadDocumentResult(document.Id);
    }
}

public sealed class UploadOptions
{
    public const string SectionName = "Upload";

    /// <summary>Tamanho máximo por arquivo (UP-01). Default: 50MB.</summary>
    public long MaxBytes { get; init; } = 50L * 1024 * 1024;
}

public sealed class UploadRejectedException : Exception
{
    public UploadRejectedException(string message)
        : base(message) { }
}

public sealed class DuplicateDocumentException : Exception
{
    public Guid ExistingDocumentId { get; }

    public DuplicateDocumentException(Guid existingDocumentId)
        : base($"Document with identical content already exists: {existingDocumentId}.")
    {
        ExistingDocumentId = existingDocumentId;
    }
}
