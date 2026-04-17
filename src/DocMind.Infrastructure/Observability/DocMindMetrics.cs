using System.Diagnostics.Metrics;

namespace DocMind.Infrastructure.Observability;

/// <summary>
/// Métricas customizadas do DocMind. Nomes estáveis — alertas no Grafana
/// dependem deles. Seguem convenção OpenTelemetry semantic conventions:
///   docmind.{domain}.{event}  [unit]
/// </summary>
public static class DocMindMetrics
{
    private static readonly Meter Meter = ObservabilityExtensions.AppMeter;

    public static readonly Counter<long> DocumentsUploaded = Meter.CreateCounter<long>(
        name: "docmind.documents.uploaded",
        unit: "{document}",
        description: "Total de documentos aceitos no upload endpoint."
    );

    public static readonly Histogram<double> ProcessingDuration = Meter.CreateHistogram<double>(
        name: "docmind.processing.duration",
        unit: "ms",
        description: "Duração de cada etapa do pipeline (extract/embed/graph)."
    );

    public static readonly Histogram<double> SearchLatency = Meter.CreateHistogram<double>(
        name: "docmind.search.latency",
        unit: "ms",
        description: "Latência de operações de busca (search.query / search.rag)."
    );
}
