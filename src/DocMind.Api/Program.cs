using DocMind.Api.Configuration;
using DocMind.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDocMindJwtAuth(builder.Configuration);
builder.Services.AddDocMindInfrastructure(builder.Configuration);
builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Liveness check — intencionalmente anônimo (AUTH-01 excepciona /health).
app.MapGet("/health", () => Results.Ok(new { status = "healthy" })).AllowAnonymous();

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Expõe a classe Program para o WebApplicationFactory dos testes.
public partial class Program { }
