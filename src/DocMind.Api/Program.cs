using DocMind.Api.Configuration;
using DocMind.Api.Middleware;
using DocMind.Infrastructure;
using DocMind.Infrastructure.Graph;
using DocMind.Infrastructure.Messaging;
using DocMind.Infrastructure.Observability;
using DocMind.Infrastructure.Persistence;
using DocMind.Infrastructure.Processing;
using DocMind.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;
using Serilog;

const string ServiceName = "docmind-api";

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog(
    (ctx, _, cfg) =>
        cfg.ReadFrom.Configuration(ctx.Configuration)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("service", ServiceName)
            .WriteTo.Console(new Serilog.Formatting.Json.JsonFormatter(renderMessage: true))
            .AddDocMindOtlp(ctx.Configuration, ServiceName)
);

builder.Services.AddDocMindObservability(builder.Configuration, ServiceName);
builder.Services.AddDocMindCors(builder.Configuration);
builder.Services.AddDocMindJwtAuth(builder.Configuration);
builder.Services.AddDocMindInfrastructure();
builder.Services.AddDocMindProcessing();
builder.Services.AddDocMindGraph();
builder.Services.AddDocMindMessagingPublisher();
builder.Services.AddDocMindApiHandlers();
builder.Services.AddDocMindSemanticSearch();
builder.Services.AddDocMindRateLimiting();
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

// Em dev, aplicamos migrations automaticamente no startup — evita o
// passo manual `dotnet ef database update`. Em produção, migrations
// rodam em pipeline dedicado (job separado), NUNCA pelo processo da API
// (para não misturar DDL com tráfego de requisições).
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<DocMindDbContext>();
    await db.Database.MigrateAsync();
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/health", () => Results.Ok(new { status = "healthy" })).AllowAnonymous();

// Ordem crítica: UseRouting → UseCors → Auth → Authorization → MapControllers.
// CORS precisa resolver a rota antes de aplicar policy e tem que vir antes
// de Auth/RateLimiter para que preflights OPTIONS não sejam barrados por 401/429.
app.UseRouting();
app.UseCors();

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program { }
