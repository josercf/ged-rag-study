using DocMind.Application.Documents;
using DocMind.Application.Graph;
using DocMind.Application.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DocMind.Api.Controllers;

[ApiController]
[Route("api/v1/documents")]
[Authorize]
public sealed class DocumentsController : ControllerBase
{
    private readonly UploadDocumentHandler _upload;
    private readonly IDocumentRepository _documents;
    private readonly IStorageService _storage;
    private readonly IGraphRepository _graph;
    private readonly ICurrentTenant _currentTenant;
    private readonly ILogger<DocumentsController> _log;

    public DocumentsController(
        UploadDocumentHandler upload,
        IDocumentRepository documents,
        IStorageService storage,
        IGraphRepository graph,
        ICurrentTenant currentTenant,
        ILogger<DocumentsController> log
    )
    {
        _upload = upload;
        _documents = documents;
        _storage = storage;
        _graph = graph;
        _currentTenant = currentTenant;
        _log = log;
    }

    /// <summary>
    /// Upload de um documento PDF. Validações:
    /// tamanho ≤ 50MB, Content-Type = application/pdf, magic bytes %PDF-.
    /// Em caso de hash duplicado, retorna 409 com o ID do documento original.
    /// </summary>
    [HttpPost]
    [RequestSizeLimit(50 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 50 * 1024 * 1024)]
    [EnableRateLimiting("upload")]
    public async Task<IActionResult> Upload(
        IFormFile file,
        CancellationToken cancellationToken
    )
    {
        if (file is null || file.Length == 0)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Missing file",
                detail: "Expected multipart/form-data with a non-empty 'file' field."
            );
        }

        await using var stream = file.OpenReadStream();
        var command = new UploadDocumentCommand(
            Filename: file.FileName,
            ContentType: file.ContentType,
            SizeBytes: file.Length,
            Content: stream
        );

        var result = await _upload.HandleAsync(command, cancellationToken);

        return Accepted(
            Url.Action(nameof(GetById), new { id = result.DocumentId }),
            new { documentId = result.DocumentId, status = "Received" }
        );
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var docs = await _documents.ListAsync(cancellationToken);
        var view = docs.Select(d => new
        {
            id = d.Id,
            filename = d.Filename,
            sizeBytes = d.SizeBytes,
            status = d.Status.ToString(),
            createdAt = d.CreatedAt,
        });
        return Ok(view);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var doc = await _documents.FindByIdAsync(id, cancellationToken);
        if (doc is null)
        {
            return NotFound();
        }

        // Labels vêm do Postgres (fonte de verdade), topics do grafo.
        // Se o grafo falhar, tolerance — topics ficam vazios e log alerta.
        var labels = await _documents.GetLabelsAsync(id, cancellationToken);
        // Graph é secundário — se Neo4j cair, degradamos graciosamente.
        // Catch amplo intencional para graceful degradation; log preserva o rastreio.
#pragma warning disable CA1031
        IReadOnlyList<string> topics;
        try
        {
            topics = await _graph.ListDocumentTopicsAsync(doc.TenantId, id, cancellationToken);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Failed to read topics for {DocumentId}; returning empty.", id);
            topics = Array.Empty<string>();
        }
#pragma warning restore CA1031

        return Ok(
            new
            {
                id = doc.Id,
                filename = doc.Filename,
                mimeType = doc.MimeType,
                sizeBytes = doc.SizeBytes,
                hash = doc.Hash.Value,
                status = doc.Status.ToString(),
                failureReason = doc.FailureReason,
                summary = doc.Summary,
                labels = labels.Select(l => new
                {
                    name = l.Name,
                    confidence = l.Confidence,
                    source = l.Source.ToString(),
                }),
                topics,
                createdAt = doc.CreatedAt,
                updatedAt = doc.UpdatedAt,
            }
        );
    }

    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
    {
        var doc = await _documents.FindByIdAsync(id, cancellationToken);
        if (doc is null)
        {
            return NotFound();
        }

        var url = await _storage.GetPresignedDownloadUrlAsync(
            doc.StorageKey,
            TimeSpan.FromMinutes(15),
            cancellationToken
        );

        return Ok(new { url = url.ToString(), expiresInSeconds = 900 });
    }
}
