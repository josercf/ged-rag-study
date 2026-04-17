using DocMind.Application.Tenancy;
using DocMind.Infrastructure;
using DocMind.Infrastructure.Graph;
using DocMind.Infrastructure.Messaging;
using DocMind.Infrastructure.Observability;
using DocMind.Infrastructure.Processing;
using DocMind.Worker.Consumers;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Serilog;

const string ServiceName = "docmind-worker";

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSerilog(
    (_, cfg) =>
        cfg.ReadFrom.Configuration(builder.Configuration)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("service", ServiceName)
            .WriteTo.Console(new Serilog.Formatting.Json.JsonFormatter(renderMessage: true))
            .AddDocMindOtlp(builder.Configuration, ServiceName)
);

builder.Services.AddDocMindObservability(builder.Configuration, ServiceName);

// Infra: DB (sem HttpContext — usamos WorkerTenantContext)
builder.Services.AddScoped<IWorkerTenantContext, WorkerTenantContext>();
builder.Services.AddScoped<ICurrentTenant>(sp =>
    sp.GetRequiredService<IWorkerTenantContext>()
);

builder.Services.AddDocMindInfrastructure();
builder.Services.AddDocMindProcessing();
builder.Services.AddDocMindGraph();

// MassTransit com consumer + retry + DLQ
builder.Services.AddMassTransit(x =>
{
    x.SetKebabCaseEndpointNameFormatter();
    x.AddConsumer<DocumentUploadedConsumer>();

    x.UsingRabbitMq(
        (ctx, cfg) =>
        {
            var config =
                ctx.GetRequiredService<IConfiguration>()
                    .GetSection(RabbitMqOptions.SectionName)
                    .Get<RabbitMqOptions>() ?? new RabbitMqOptions();
            config.Validate();

            cfg.Host(
                config.Host,
                config.Port,
                config.VirtualHost,
                h =>
                {
                    h.Username(config.Username);
                    h.Password(config.Password);
                }
            );

            // 3 tentativas com backoff exponencial antes de DLQ
            cfg.UseMessageRetry(r => r.Exponential(
                3,
                TimeSpan.FromSeconds(5),
                TimeSpan.FromMinutes(2),
                TimeSpan.FromSeconds(10)
            ));
            cfg.UseInMemoryOutbox(ctx);

            cfg.ConfigureEndpoints(ctx);
        }
    );
});

var host = builder.Build();
host.Run();

public partial class Program { }
