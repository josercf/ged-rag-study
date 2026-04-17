using System.Collections.Concurrent;
using DocMind.Application.Auditing;
using DocMind.Application.Documents;
using DocMind.Application.Persistence;
using DocMind.Application.Processing;
using DocMind.Application.Tenancy;
using DocMind.Domain.Auditing;
using DocMind.Domain.Documents;
using DocMind.Domain.Tenancy;
using DocMind.Worker.Consumers;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DocMind.Worker.Tests.Consumers;

/// <summary>
/// Cobre o consumer com todas as dependências externas trocadas por fakes.
/// Isola a lógica do pipeline (status transitions, ordem de chamadas, idempotência,
/// publicação em DLQ via throw) sem tocar em Postgres/MinIO/Ollama/Qdrant reais.
/// </summary>
[Trait("Category", "Unit")]
public sealed class DocumentUploadedConsumerTests
{
    [Fact]
    public async Task Consume_HappyPath_PersistsChunks_AndMarksProcessed()
    {
        var fixture = new Fixture();
        var doc = fixture.SeedDocument();

        await using var provider = fixture.BuildProvider();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        await harness.Bus.Publish(new DocumentUploadedMessage(doc.Id, fixture.Tenant.Value));

        var consumed = await harness
            .GetConsumerHarness<DocumentUploadedConsumer>()
            .Consumed.Any<DocumentUploadedMessage>();
        consumed.Should().BeTrue();

        fixture.Document.Status.Should().Be(DocumentStatus.Processed);
        fixture.Document.Summary.Should().Be("resumo de teste");
        fixture.Vectors.UpsertedChunks.Should().HaveCount(2);
        fixture.Vectors.UpsertedChunks.Should().OnlyContain(c => c.Embedding.Length == 3);
        fixture.Audit.Entries.Should().Contain(e => e.Action == "document.processed");

        await harness.Stop();
    }

    [Fact]
    public async Task Consume_DocumentAlreadyProcessed_IsIdempotent()
    {
        var fixture = new Fixture();
        var doc = fixture.SeedDocument();
        doc.TransitionTo(DocumentStatus.Extracting);
        doc.TransitionTo(DocumentStatus.Embedding);
        doc.TransitionTo(DocumentStatus.Classifying);
        doc.TransitionTo(DocumentStatus.Processed);

        await using var provider = fixture.BuildProvider();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        await harness.Bus.Publish(new DocumentUploadedMessage(doc.Id, fixture.Tenant.Value));
        await harness
            .GetConsumerHarness<DocumentUploadedConsumer>()
            .Consumed.Any<DocumentUploadedMessage>();

        fixture.Extractor.Calls.Should().Be(0);
        fixture.Vectors.UpsertedChunks.Should().BeEmpty();

        await harness.Stop();
    }

    [Fact]
    public async Task Consume_DiscardsLabelsBelowConfidenceThreshold()
    {
        var fixture = new Fixture();
        var doc = fixture.SeedDocument();
        fixture.Classifier.NextResult = new DocMind.Application.Processing.Classification(
            Category: "contrato",
            Labels: new[]
            {
                new DocMind.Application.Processing.ClassifiedLabel("alta", 0.9),
                new DocMind.Application.Processing.ClassifiedLabel("limite", 0.5),
                new DocMind.Application.Processing.ClassifiedLabel("baixa", 0.3),
            },
            Topics: new[] { "NDA" },
            Summary: "",
            Language: "pt"
        );

        await using var provider = fixture.BuildProvider();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        await harness.Bus.Publish(new DocumentUploadedMessage(doc.Id, fixture.Tenant.Value));
        await harness
            .GetConsumerHarness<DocumentUploadedConsumer>()
            .Consumed.Any<DocumentUploadedMessage>();

        fixture.Labels.Assignments.Should().HaveCount(2);
        fixture.Labels.Assignments.Select(a => a.Confidence).Should().OnlyContain(c => c >= 0.5);
        fixture.Labels.Labels.Select(l => l.Name).Should().Contain(new[] { "alta", "limite" });
        fixture.Labels.Labels.Select(l => l.Name).Should().NotContain("baixa");
        fixture.Classifier.Calls.Should().Be(1);

        await harness.Stop();
    }

    [Fact]
    public async Task Consume_WhenExtractorThrows_MarksFailed_AndRethrowsForRetry()
    {
        var fixture = new Fixture { ExtractorThrows = new InvalidDataException("Corrupted PDF") };
        fixture.SeedDocument();

        await using var provider = fixture.BuildProvider();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        await harness.Bus.Publish(
            new DocumentUploadedMessage(fixture.Document.Id, fixture.Tenant.Value)
        );

        // TestHarness captura exceções consumidas — espera por falha observável.
        var failed = await harness.Consumed.Any<DocumentUploadedMessage>(
            x => x.Exception is not null
        );
        failed.Should().BeTrue();

        fixture.Document.Status.Should().Be(DocumentStatus.Failed);
        fixture.Document.FailureReason.Should().Contain("Corrupted PDF");
        fixture.Audit.Entries.Should().Contain(e => e.Action == "document.processing-failed");

        await harness.Stop();
    }

    /// <summary>
    /// Wiring compartilhado dos testes: builda um provider com o consumer real
    /// e versões in-memory das dependências.
    /// </summary>
    private sealed class Fixture
    {
        public TenantId Tenant { get; } = new(Guid.NewGuid());
        public Document Document { get; private set; } = null!;
        public FakeDocumentRepository Repo { get; } = new();
        public FakeStorage Storage { get; } = new();
        public FakeTextExtractor Extractor { get; } = new();
        public FakeEmbedder Embedder { get; } = new();
        public FakeVectorStore Vectors { get; } = new();
        public FakeGraphRepository Graph { get; } = new();
        public FakeClassifier Classifier { get; } = new();
        public FakeLabelRepository Labels { get; } = new();
        public FakeAuditLog Audit { get; } = new();
        public FakeUnitOfWork Uow { get; } = new();
        public Exception? ExtractorThrows { get; init; }

        public Document SeedDocument()
        {
            Extractor.Throws = ExtractorThrows;

            var content = "hello"u8.ToArray();
            Document = Document.Upload(
                Tenant,
                "sample.pdf",
                "application/pdf",
                content.Length,
                FileHash.FromBytes(content)
            );
            Repo.Add(Document);
            return Document;
        }

        public ServiceProvider BuildProvider()
        {
            var services = new ServiceCollection();

            services.AddMassTransitTestHarness(x =>
            {
                x.AddConsumer<DocumentUploadedConsumer>();
            });

            services.AddSingleton<IWorkerTenantContext, WorkerTenantContext>();
            services.AddSingleton<ICurrentTenant>(sp => sp.GetRequiredService<IWorkerTenantContext>());
            services.AddSingleton<IDocumentRepository>(Repo);
            services.AddSingleton<IStorageService>(Storage);
            services.AddSingleton<ITextExtractor>(Extractor);
            services.AddSingleton<IEmbeddingService>(Embedder);
            services.AddSingleton<IVectorStore>(Vectors);
            services.AddSingleton<DocMind.Application.Graph.IGraphRepository>(Graph);
            services.AddSingleton<DocMind.Application.Processing.IClassifier>(Classifier);
            services.AddSingleton<DocMind.Application.Documents.ILabelRepository>(Labels);
            services.AddSingleton<IAuditLogRepository>(Audit);
            services.AddSingleton<IUnitOfWork>(Uow);
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton(NullLoggerFactory.Instance);
            services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(Microsoft.Extensions.Logging.Abstractions.NullLogger<>));

            return services.BuildServiceProvider();
        }
    }

    private sealed class FakeDocumentRepository : IDocumentRepository
    {
        private readonly ConcurrentDictionary<Guid, Document> _docs = new();

        public void Add(Document document) => _docs[document.Id] = document;

        public Task<Document?> FindByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(_docs.TryGetValue(id, out var d) ? d : null);

        public Task<Document?> FindByHashAsync(FileHash hash, CancellationToken ct = default) =>
            Task.FromResult<Document?>(_docs.Values.FirstOrDefault(d => d.Hash == hash));

        public Task<IReadOnlyList<Document>> ListAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Document>>(_docs.Values.ToList());

        public Task<IReadOnlyList<DocumentLabelView>> GetLabelsAsync(
            Guid documentId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<DocumentLabelView>>(Array.Empty<DocumentLabelView>());
    }

    private sealed class FakeStorage : IStorageService
    {
        public Task UploadAsync(
            DocMind.Domain.Documents.StorageKey k,
            Stream c,
            long l,
            string ct,
            CancellationToken token = default
        ) => Task.CompletedTask;

        public Task DownloadAsync(
            DocMind.Domain.Documents.StorageKey k,
            Stream destination,
            CancellationToken token = default
        )
        {
            // FakeTextExtractor ignora o conteúdo; bastam uns bytes.
            destination.Write("fake pdf bytes"u8);
            return Task.CompletedTask;
        }

        public Task RemoveAsync(
            DocMind.Domain.Documents.StorageKey k,
            CancellationToken token = default
        ) => Task.CompletedTask;

        public Task<Uri> GetPresignedDownloadUrlAsync(
            DocMind.Domain.Documents.StorageKey k,
            TimeSpan ttl,
            CancellationToken token = default
        ) => Task.FromResult(new Uri("http://localhost/ignored"));
    }

    private sealed class FakeTextExtractor : ITextExtractor
    {
        public int Calls;
        public Exception? Throws;

        public Task<string> ExtractAsync(Stream pdf, CancellationToken ct = default)
        {
            Interlocked.Increment(ref Calls);
            if (Throws is not null)
            {
                throw Throws;
            }
            return Task.FromResult(
                "Conteúdo do documento."
                    + "\n\n"
                    + new string('a', 2100) // força >1 chunk
            );
        }
    }

    private sealed class FakeEmbedder : IEmbeddingService
    {
        public Task<float[]> EmbedAsync(string text, CancellationToken ct = default) =>
            Task.FromResult(new float[] { 0.1f, 0.2f, 0.3f });

        public Task<IReadOnlyList<float[]>> EmbedBatchAsync(
            IReadOnlyList<string> texts,
            CancellationToken ct = default
        )
        {
            var vectors = texts.Select(_ => new float[] { 0.1f, 0.2f, 0.3f }).ToArray();
            return Task.FromResult<IReadOnlyList<float[]>>(vectors);
        }
    }

    private sealed class FakeVectorStore : IVectorStore
    {
        public List<VectorChunk> UpsertedChunks { get; } = new();

        public Task UpsertChunksAsync(
            TenantId tenantId,
            Guid documentId,
            IReadOnlyList<VectorChunk> chunks,
            CancellationToken ct = default
        )
        {
            UpsertedChunks.AddRange(chunks);
            return Task.CompletedTask;
        }

        public Task RemoveDocumentAsync(TenantId tenantId, Guid documentId, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<VectorSearchHit>> SearchAsync(
            TenantId tenantId,
            ReadOnlyMemory<float> queryEmbedding,
            int topK,
            double minScore,
            IReadOnlyCollection<Guid>? documentScope,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<VectorSearchHit>>(Array.Empty<VectorSearchHit>());
    }

    private sealed class FakeAuditLog : IAuditLogRepository
    {
        public List<AuditEntry> Entries { get; } = new();

        public void Add(AuditEntry entry) => Entries.Add(entry);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken ct = default) => Task.FromResult(0);
    }

    public sealed class FakeGraphRepository : DocMind.Application.Graph.IGraphRepository
    {
        public int IndexedCount { get; private set; }
        public List<(TenantId Tenant, Guid Doc)> Indexed { get; } = new();

        public Task EnsureTenantAsync(TenantId tenantId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task IndexDocumentAsync(
            TenantId tenantId,
            Guid documentId,
            string title,
            IReadOnlyList<DocMind.Application.Graph.GraphLabelAssignment> labels,
            IReadOnlyList<string> topics,
            CancellationToken cancellationToken = default
        )
        {
            IndexedCount++;
            Indexed.Add((tenantId, documentId));
            return Task.CompletedTask;
        }

        public Task RemoveDocumentAsync(TenantId tenantId, Guid documentId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<DocMind.Application.Graph.GraphDocumentSummary>> FindRelatedAsync(
            TenantId tenantId,
            Guid documentId,
            int limit,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<DocMind.Application.Graph.GraphDocumentSummary>>(
            Array.Empty<DocMind.Application.Graph.GraphDocumentSummary>()
        );

        public Task<IReadOnlyList<DocMind.Application.Graph.GraphDocumentSummary>> FindDocumentsByLabelAsync(
            TenantId tenantId,
            string labelName,
            int limit,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<DocMind.Application.Graph.GraphDocumentSummary>>(
            Array.Empty<DocMind.Application.Graph.GraphDocumentSummary>()
        );

        public Task<IReadOnlyList<DocMind.Application.Graph.GraphTopic>> ListTenantTopicsAsync(
            TenantId tenantId,
            int limit,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<DocMind.Application.Graph.GraphTopic>>(
            Array.Empty<DocMind.Application.Graph.GraphTopic>()
        );

        public Task<IReadOnlyList<string>> ListDocumentTopicsAsync(
            TenantId tenantId,
            Guid documentId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
    }

    public sealed class FakeClassifier : DocMind.Application.Processing.IClassifier
    {
        public int Calls { get; private set; }
        public DocMind.Application.Processing.Classification NextResult { get; set; } =
            new(
                Category: "outros",
                Labels: new[] { new DocMind.Application.Processing.ClassifiedLabel("contrato", 0.88) },
                Topics: new[] { "LGPD" },
                Summary: "resumo de teste",
                Language: "pt"
            );

        public Task<DocMind.Application.Processing.Classification> ClassifyAsync(
            string text,
            CancellationToken cancellationToken = default
        )
        {
            Calls++;
            return Task.FromResult(NextResult);
        }
    }

    public sealed class FakeLabelRepository : DocMind.Application.Documents.ILabelRepository
    {
        public List<DocMind.Domain.Labels.Label> Labels { get; } = new();
        public List<DocMind.Domain.Labels.DocumentLabel> Assignments { get; } = new();

        public Task<DocMind.Domain.Labels.Label> GetOrCreateAsync(
            TenantId tenantId,
            string name,
            CancellationToken cancellationToken = default
        )
        {
            var normalized = name.Trim();
            var existing = Labels.FirstOrDefault(l =>
                string.Equals(l.Name, normalized, StringComparison.OrdinalIgnoreCase)
            );
            if (existing is not null)
            {
                return Task.FromResult(existing);
            }
            var created = DocMind.Domain.Labels.Label.Create(tenantId, name);
            Labels.Add(created);
            return Task.FromResult(created);
        }

        public void AddDocumentLabel(DocMind.Domain.Labels.DocumentLabel assignment) =>
            Assignments.Add(assignment);
    }
}
