using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using DocMind.Application.Auditing;
using DocMind.Application.Persistence;
using DocMind.Application.Search;
using DocMind.Application.Tenancy;
using DocMind.Domain.Auditing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DocMind.Api.Controllers;

[ApiController]
[Route("api/v1/search")]
[Authorize]
[EnableRateLimiting("search")]
public sealed class SearchController : ControllerBase
{
    private static readonly TimeSpan AskTimeout = TimeSpan.FromSeconds(30);

    private readonly ISemanticSearchService _search;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentTenant _currentTenant;
    private readonly TimeProvider _clock;
    private readonly ILogger<SearchController> _log;

    public SearchController(
        ISemanticSearchService search,
        IAuditLogRepository audit,
        IUnitOfWork uow,
        ICurrentTenant currentTenant,
        TimeProvider clock,
        ILogger<SearchController> log
    )
    {
        _search = search;
        _audit = audit;
        _uow = uow;
        _currentTenant = currentTenant;
        _clock = clock;
        _log = log;
    }

    [HttpPost]
    public async Task<IActionResult> Search(
        [FromBody] SearchRequest request,
        CancellationToken cancellationToken
    )
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var started = _clock.GetUtcNow();
        var results = await _search
            .SearchAsync(request.Query, request.TopK, request.MinScore, cancellationToken)
            .ConfigureAwait(false);
        var elapsed = _clock.GetUtcNow() - started;

        WriteAuditEntry("search.query", request.Query, request.TopK, results.Count, elapsed);
        await _uow.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Ok(new { results });
    }

    [HttpPost("ask")]
    public async Task<IActionResult> Ask(
        [FromBody] AskRequest request,
        CancellationToken cancellationToken
    )
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        // Linked CTS: cancela por deadline de 30s OU por abort do cliente (RL-03).
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(AskTimeout);

        var started = _clock.GetUtcNow();
        RagAnswer answer;
        try
        {
            answer = await _search
                .AskAsync(request.Question, request.DocumentIds, cts.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Problem(
                statusCode: StatusCodes.Status504GatewayTimeout,
                title: "RAG timeout",
                detail: $"Request exceeded {AskTimeout.TotalSeconds:F0}s deadline."
            );
        }
        var elapsed = _clock.GetUtcNow() - started;

        WriteAuditEntry("search.rag", request.Question, 5, answer.References.Count, elapsed);
        await _uow.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Ok(answer);
    }

    private void WriteAuditEntry(
        string action,
        string queryOrQuestion,
        int topK,
        int resultCount,
        TimeSpan elapsed
    )
    {
        // AUD-03: nunca gravar o conteúdo da query em logs nem audit. Só hash.
        var tenant = _currentTenant.Require();
        var hash = HashQuery(queryOrQuestion);
        _audit.Add(
            AuditEntry.Record(
                tenant,
                tenant.Value,
                action,
                "query",
                hash,
                metadata: $"{{\"topK\":{topK},\"results\":{resultCount},\"elapsedMs\":{elapsed.TotalMilliseconds:F0}}}",
                clock: _clock
            )
        );

        _log.LogInformation(
            "{Action} tenant={TenantId} queryHash={Hash} topK={TopK} results={Count} elapsedMs={ElapsedMs}",
            action,
            tenant.Value,
            hash,
            topK,
            resultCount,
            (long)elapsed.TotalMilliseconds
        );
    }

    private static string HashQuery(string input)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(input.Trim().ToLowerInvariant()), hash);
        return Convert.ToHexStringLower(hash)[..16];
    }

    public sealed class SearchRequest
    {
        [Required(AllowEmptyStrings = false)]
        [StringLength(2000)]
        public string Query { get; init; } = string.Empty;

        [Range(1, 50)]
        public int TopK { get; init; } = 10;

        [Range(0.0, 1.0)]
        public double MinScore { get; init; } = 0.7;
    }

    public sealed class AskRequest
    {
        [Required(AllowEmptyStrings = false)]
        [StringLength(2000)]
        public string Question { get; init; } = string.Empty;

        public IReadOnlyCollection<Guid>? DocumentIds { get; init; }
    }
}
