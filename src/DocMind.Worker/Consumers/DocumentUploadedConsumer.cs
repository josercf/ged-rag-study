using DocMind.Application.Auditing;
using DocMind.Application.Documents;
using DocMind.Application.Graph;
using DocMind.Application.Persistence;
using DocMind.Application.Processing;
using DocMind.Application.Tenancy;
using DocMind.Domain.Auditing;
using DocMind.Domain.Documents;
using DocMind.Domain.Labels;
using DocMind.Domain.Tenancy;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace DocMind.Worker.Consumers;

/// <summary>
/// Orquestra o pipeline de processamento:
///   1. Revalida documento no DB (contrato carrega só IDs — DF2)
///   2. Baixa binário do MinIO
///   3. Extrai texto (PdfPig)
///   4. Particiona em chunks
///   5. Gera embeddings em batch (Ollama bge-m3)
///   6. Upsert no Qdrant
///   7. Transita status para Processed (ou Failed)
///
/// Idempotência:
///   - Documento já Processed → skip (idempotente para retries)
///   - Qdrant upsert é idempotente por (documentId, chunkIndex)
///
/// Resiliência:
///   - Retry com backoff configurado pelo host (3 tentativas)
///   - Exceção não capturada → vai para DLQ (document-uploaded_error)
/// </summary>
public sealed class DocumentUploadedConsumer : IConsumer<DocumentUploadedMessage>
{
    private readonly IDocumentRepository _documents;
    private readonly IStorageService _storage;
    private readonly ITextExtractor _extractor;
    private readonly IEmbeddingService _embeddings;
    private readonly IVectorStore _vectors;
    private readonly IGraphRepository _graph;
    private readonly IClassifier _classifier;
    private readonly ILabelRepository _labels;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _uow;
    private readonly IWorkerTenantContext _tenantContext;
    private readonly TimeProvider _clock;
    private readonly ILogger<DocumentUploadedConsumer> _log;

    public DocumentUploadedConsumer(
        IDocumentRepository documents,
        IStorageService storage,
        ITextExtractor extractor,
        IEmbeddingService embeddings,
        IVectorStore vectors,
        IGraphRepository graph,
        IClassifier classifier,
        ILabelRepository labels,
        IAuditLogRepository audit,
        IUnitOfWork uow,
        IWorkerTenantContext tenantContext,
        TimeProvider clock,
        ILogger<DocumentUploadedConsumer> log
    )
    {
        _documents = documents;
        _storage = storage;
        _extractor = extractor;
        _embeddings = embeddings;
        _vectors = vectors;
        _graph = graph;
        _classifier = classifier;
        _labels = labels;
        _audit = audit;
        _uow = uow;
        _tenantContext = tenantContext;
        _clock = clock;
        _log = log;
    }

    public async Task Consume(ConsumeContext<DocumentUploadedMessage> context)
    {
        var msg = context.Message;
        var tenantId = new TenantId(msg.TenantId);

        // Define o tenant na sessão — TenantSessionInterceptor vai propagar
        // para o Postgres (AUTZ-03) e MinioStorageService vai usá-lo.
        _tenantContext.Assign(tenantId);

        var doc = await _documents
            .FindByIdAsync(msg.DocumentId, context.CancellationToken)
            .ConfigureAwait(false);
        if (doc is null)
        {
            _log.LogWarning(
                "Received DocumentUploaded for missing {DocumentId} (tenant {TenantId}); skipping.",
                msg.DocumentId,
                msg.TenantId
            );
            return;
        }

        if (doc.Status is DocumentStatus.Processed)
        {
            _log.LogInformation("{DocumentId} already Processed — idempotent skip.", doc.Id);
            return;
        }

        try
        {
            await ProcessAsync(doc, context.CancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.LogError(
                ex,
                "Processing {DocumentId} failed: {Message}",
                doc.Id,
                ex.Message
            );
            doc.Fail(ex.Message, _clock);
            _audit.Add(
                AuditEntry.Record(
                    tenantId,
                    tenantId.Value,
                    "document.processing-failed",
                    "document",
                    doc.Id.ToString(),
                    metadata: $"{{\"error\":\"{Escape(ex.Message)}\"}}",
                    clock: _clock
                )
            );
            await _uow.SaveChangesAsync(context.CancellationToken).ConfigureAwait(false);
            throw; // MassTransit retry/DLQ
        }
    }

    private async Task ProcessAsync(Document doc, CancellationToken ct)
    {
        // 1. Download do binário direto do storage — worker é um consumer
        // interno confiável; pula o overhead de pre-signed URL.
        await using var pdfStream = new MemoryStream();
        await _storage.DownloadAsync(doc.StorageKey, pdfStream, ct).ConfigureAwait(false);
        pdfStream.Position = 0;

        // 2. Extrai texto
        doc.TransitionTo(DocumentStatus.Extracting, _clock);
        await _uow.SaveChangesAsync(ct).ConfigureAwait(false);

        var text = await _extractor.ExtractAsync(pdfStream, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException(
                "PDF has no extractable text (scanned?). LVM fallback not yet implemented."
            );
        }

        // 3. Chunking
        var chunks = TextChunker.Chunk(text);
        _log.LogInformation("Extracted {Chars} chars into {Chunks} chunks from {DocumentId}.",
            text.Length, chunks.Count, doc.Id);

        // 4. Embeddings em batch
        doc.TransitionTo(DocumentStatus.Embedding, _clock);
        await _uow.SaveChangesAsync(ct).ConfigureAwait(false);

        var vectors = await _embeddings
            .EmbedBatchAsync(chunks, ct)
            .ConfigureAwait(false);

        // 5. Qdrant
        var vectorChunks = new List<VectorChunk>(chunks.Count);
        for (var i = 0; i < chunks.Count; i++)
        {
            vectorChunks.Add(new VectorChunk(i, chunks[i], vectors[i]));
        }
        await _vectors
            .UpsertChunksAsync(doc.TenantId, doc.Id, vectorChunks, ct)
            .ConfigureAwait(false);

        // 6. Classificação com Gemma 4 — gera categoria, labels e tópicos.
        // Labels com confidence < 0.5 são descartadas; <= 5 persistidas.
        doc.TransitionTo(DocumentStatus.Classifying, _clock);
        await _uow.SaveChangesAsync(ct).ConfigureAwait(false);

        var classification = await _classifier
            .ClassifyAsync(text, ct)
            .ConfigureAwait(false);

        var persistedLabels = new List<GraphLabelAssignment>();
        foreach (var classified in classification.Labels)
        {
            if (classified.Confidence < 0.5)
            {
                continue;
            }
            var label = await _labels
                .GetOrCreateAsync(doc.TenantId, classified.Name, ct)
                .ConfigureAwait(false);
            _labels.AddDocumentLabel(
                DocumentLabel.ByAi(doc.TenantId, doc.Id, label.Id, classified.Confidence, _clock)
            );
            persistedLabels.Add(new GraphLabelAssignment(label.Name, classified.Confidence));
        }

        // Persiste o resumo gerado pelo modelo (pode ser vazio).
        doc.AssignSummary(classification.Summary, _clock);

        // 7. Indexação no grafo com labels e tópicos reais.
        await _graph
            .IndexDocumentAsync(
                doc.TenantId,
                doc.Id,
                doc.Filename,
                persistedLabels,
                classification.Topics,
                ct
            )
            .ConfigureAwait(false);

        doc.TransitionTo(DocumentStatus.Processed, _clock);
        _audit.Add(
            AuditEntry.Record(
                doc.TenantId,
                doc.TenantId.Value,
                "document.processed",
                "document",
                doc.Id.ToString(),
                metadata: $"{{\"chunks\":{chunks.Count}}}",
                clock: _clock
            )
        );
        await _uow.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
