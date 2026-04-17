using System.Diagnostics.Metrics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Sinks.OpenTelemetry;

namespace DocMind.Infrastructure.Observability;

/// <summary>
/// Configura OpenTelemetry (traces + metrics) e Serilog com sink OTLP.
///
/// Filosofia: instrumentação vendor-neutral via OTLP. O OTel Collector
/// decide para quais backends exporta (Prometheus/Tempo/Loki). Se trocarmos
/// o stack, só o collector muda — nenhum service precisa alterar código.
///
/// Privacidade: instrumentação automática não capta body de request. O que
/// adicionamos manualmente (activities, spans com atributos) NUNCA deve
/// carregar conteúdo de documento, query ou resposta de RAG (AUD-03).
/// </summary>
public static class ObservabilityExtensions
{
    /// <summary>
    /// Meter global do DocMind — use para counters/histograms customizados.
    /// Nome estável permite alertas no Grafana que não quebram com upgrade.
    /// </summary>
    public static readonly Meter AppMeter = new("DocMind", "1.0.0");

    public static IServiceCollection AddDocMindObservability(
        this IServiceCollection services,
        IConfiguration configuration,
        string serviceName
    )
    {
        var options = configuration.GetSection(OtelOptions.SectionName).Get<OtelOptions>()
            ?? new OtelOptions();

        var resource = ResourceBuilder
            .CreateDefault()
            .AddService(serviceName: serviceName, serviceVersion: options.ServiceVersion)
            .AddAttributes(
                new[]
                {
                    new KeyValuePair<string, object>("deployment.environment", options.Environment),
                }
            );

        services
            .AddOpenTelemetry()
            .WithTracing(tracing =>
            {
                tracing
                    .SetResourceBuilder(resource)
                    .AddAspNetCoreInstrumentation(o =>
                    {
                        // Filtra health checks e openapi para não poluir traces.
                        o.Filter = ctx =>
                            !ctx.Request.Path.StartsWithSegments("/health")
                            && !ctx.Request.Path.StartsWithSegments("/openapi");
                    })
                    .AddHttpClientInstrumentation()
                    .AddEntityFrameworkCoreInstrumentation(o =>
                    {
                        // SetDbStatementForText=false evita logar SQL completo,
                        // que pode conter valores sensíveis (AUD-03).
                        o.SetDbStatementForText = false;
                    })
                    .AddSource("DocMind.*") // spans customizados que usarmos
                    .AddOtlpExporter(otlp =>
                    {
                        otlp.Endpoint = new Uri(options.Endpoint);
                        otlp.Protocol = options.ProtocolEnum;
                    });
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .SetResourceBuilder(resource)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddMeter(AppMeter.Name)
                    .AddOtlpExporter(otlp =>
                    {
                        otlp.Endpoint = new Uri(options.Endpoint);
                        otlp.Protocol = options.ProtocolEnum;
                    });
            });

        return services;
    }

    /// <summary>
    /// Configura Serilog para enviar logs ao OTel Collector além do console.
    /// Campos sensíveis (ver AUD-03) devem ser filtrados pelo chamador antes
    /// de logar — não há redação automática aqui.
    /// </summary>
    public static LoggerConfiguration AddDocMindOtlp(
        this LoggerConfiguration cfg,
        IConfiguration configuration,
        string serviceName
    )
    {
        var options = configuration.GetSection(OtelOptions.SectionName).Get<OtelOptions>()
            ?? new OtelOptions();

        return cfg.WriteTo.OpenTelemetry(opts =>
        {
            opts.Endpoint = options.Endpoint;
            opts.Protocol =
                options.ProtocolEnum == OpenTelemetry.Exporter.OtlpExportProtocol.Grpc
                    ? OtlpProtocol.Grpc
                    : OtlpProtocol.HttpProtobuf;
            opts.ResourceAttributes = new Dictionary<string, object>
            {
                ["service.name"] = serviceName,
                ["service.version"] = options.ServiceVersion,
                ["deployment.environment"] = options.Environment,
            };
        });
    }
}

public sealed class OtelOptions
{
    public const string SectionName = "Otel";

    public string Endpoint { get; init; } = "http://otel-collector:4317";
    public string Protocol { get; init; } = "grpc";
    public string ServiceVersion { get; init; } = "1.0.0";
    public string Environment { get; init; } = "development";

    internal OpenTelemetry.Exporter.OtlpExportProtocol ProtocolEnum =>
        Protocol.Equals("http", StringComparison.OrdinalIgnoreCase)
            ? OpenTelemetry.Exporter.OtlpExportProtocol.HttpProtobuf
            : OpenTelemetry.Exporter.OtlpExportProtocol.Grpc;
}
