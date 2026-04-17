namespace DocMind.Api.Middleware;

/// <summary>
/// Garante que toda requisição tenha um correlation id. Se o cliente enviar
/// <c>X-Correlation-ID</c>, respeitamos; caso contrário, geramos um. O valor
/// é espelhado no response header e fica disponível no <c>HttpContext.TraceIdentifier</c>
/// para enrichers do Serilog (AUD-04).
/// </summary>
internal sealed class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-ID";
    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers[HeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlationId))
        {
            correlationId = Guid.CreateVersion7().ToString("N");
        }

        context.TraceIdentifier = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        await _next(context).ConfigureAwait(false);
    }
}
