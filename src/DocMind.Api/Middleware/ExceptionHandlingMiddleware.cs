using DocMind.Application.Documents;
using Microsoft.AspNetCore.Mvc;

namespace DocMind.Api.Middleware;

/// <summary>
/// Converte exceções não-tratadas em respostas ProblemDetails (RFC 7807).
/// Nunca expõe stack trace ao cliente (A05 — Security Misconfiguration).
/// </summary>
internal sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _log;
    private readonly IHostEnvironment _env;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> log,
        IHostEnvironment env
    )
    {
        _next = next;
        _log = log;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context).ConfigureAwait(false);
        }
        catch (UploadRejectedException ex)
        {
            await WriteProblemAsync(
                context,
                StatusCodes.Status400BadRequest,
                "Upload rejected",
                ex.Message
            );
        }
        catch (DuplicateDocumentException ex)
        {
            await WriteProblemAsync(
                context,
                StatusCodes.Status409Conflict,
                "Duplicate document",
                ex.Message,
                extensions: new Dictionary<string, object?>
                {
                    ["existingDocumentId"] = ex.ExistingDocumentId,
                }
            );
        }
        catch (Exception ex)
        {
            _log.LogError(
                ex,
                "Unhandled exception on {Method} {Path}",
                context.Request.Method,
                context.Request.Path
            );
            // Em dev/testing incluímos tipo + mensagem para acelerar debug;
            // em produção, nunca expomos detalhes internos (A05 OWASP).
            var detail = _env.IsProduction()
                ? "An unexpected error occurred."
                : $"{ex.GetType().Name}: {ex.Message}";
            await WriteProblemAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "Internal server error",
                detail
            );
        }
    }

    private static async Task WriteProblemAsync(
        HttpContext context,
        int status,
        string title,
        string detail,
        IDictionary<string, object?>? extensions = null
    )
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path,
        };
        problem.Extensions["correlationId"] = context.TraceIdentifier;
        if (extensions is not null)
        {
            foreach (var (k, v) in extensions)
            {
                problem.Extensions[k] = v;
            }
        }

        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(problem);
    }
}
