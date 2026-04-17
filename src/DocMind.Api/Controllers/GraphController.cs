using DocMind.Application.Graph;
using DocMind.Application.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocMind.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class GraphController : ControllerBase
{
    private const int DefaultLimit = 10;
    private const int MaxLimit = 50;

    private readonly IGraphRepository _graph;
    private readonly ICurrentTenant _currentTenant;

    public GraphController(IGraphRepository graph, ICurrentTenant currentTenant)
    {
        _graph = graph;
        _currentTenant = currentTenant;
    }

    [HttpGet("documents/{id:guid}/related")]
    public async Task<IActionResult> Related(
        Guid id,
        [FromQuery] int? limit,
        CancellationToken cancellationToken
    )
    {
        var take = ClampLimit(limit ?? DefaultLimit);
        var tenant = _currentTenant.Require();
        var related = await _graph
            .FindRelatedAsync(tenant, id, take, cancellationToken)
            .ConfigureAwait(false);
        return Ok(related);
    }

    [HttpGet("labels/{name}/documents")]
    public async Task<IActionResult> ByLabel(
        string name,
        [FromQuery] int? limit,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return BadRequest(new { error = "Label name is required." });
        }

        var take = ClampLimit(limit ?? MaxLimit);
        var tenant = _currentTenant.Require();
        var docs = await _graph
            .FindDocumentsByLabelAsync(tenant, name, take, cancellationToken)
            .ConfigureAwait(false);
        return Ok(docs);
    }

    [HttpGet("topics")]
    public async Task<IActionResult> Topics(
        [FromQuery] int? limit,
        CancellationToken cancellationToken
    )
    {
        var take = ClampLimit(limit ?? MaxLimit);
        var tenant = _currentTenant.Require();
        var topics = await _graph
            .ListTenantTopicsAsync(tenant, take, cancellationToken)
            .ConfigureAwait(false);
        return Ok(topics);
    }

    private static int ClampLimit(int value) => value switch
    {
        < 1 => 1,
        > MaxLimit => MaxLimit,
        _ => value,
    };
}
