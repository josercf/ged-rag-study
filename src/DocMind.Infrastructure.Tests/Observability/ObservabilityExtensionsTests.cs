using DocMind.Infrastructure.Observability;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace DocMind.Infrastructure.Tests.Observability;

[Trait("Category", "Unit")]
public sealed class ObservabilityExtensionsTests
{
    [Fact]
    public void AddDocMindObservability_RegistersTracerAndMeter()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Otel:Endpoint"] = "http://localhost:4317",
                    ["Otel:Protocol"] = "grpc",
                    ["Otel:Environment"] = "test",
                }
            )
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDocMindObservability(config, "docmind-test");

        using var provider = services.BuildServiceProvider();

        provider.GetService<TracerProvider>().Should().NotBeNull();
        provider.GetService<MeterProvider>().Should().NotBeNull();
    }

    [Fact]
    public void Metrics_EmitsToCustomMeter()
    {
        // Valida que o meter global exposto é o mesmo que DocMindMetrics usa.
        DocMindMetrics.DocumentsUploaded.Should().NotBeNull();
        DocMindMetrics.ProcessingDuration.Should().NotBeNull();
        DocMindMetrics.SearchLatency.Should().NotBeNull();

        DocMindMetrics
            .DocumentsUploaded.Meter.Name.Should()
            .Be(ObservabilityExtensions.AppMeter.Name);
    }
}
