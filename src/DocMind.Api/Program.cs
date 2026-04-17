using DocMind.Api.Configuration;
using DocMind.Api.Middleware;
using DocMind.Infrastructure;
using DocMind.Infrastructure.Graph;
using DocMind.Infrastructure.Messaging;
using DocMind.Infrastructure.Processing;
using DocMind.Infrastructure.Search;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog(
    (ctx, _, cfg) =>
        cfg.ReadFrom.Configuration(ctx.Configuration)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("service", "docmind-api")
            .WriteTo.Console(new Serilog.Formatting.Json.JsonFormatter(renderMessage: true))
);

builder.Services.AddDocMindJwtAuth(builder.Configuration);
builder.Services.AddDocMindInfrastructure();
builder.Services.AddDocMindProcessing();
builder.Services.AddDocMindGraph();
builder.Services.AddDocMindMessagingPublisher();
builder.Services.AddDocMindSemanticSearch();
builder.Services.AddDocMindRateLimiting();
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/health", () => Results.Ok(new { status = "healthy" })).AllowAnonymous();

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program { }
