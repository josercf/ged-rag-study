using DocMind.Application.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocMind.Api.Controllers;

/// <summary>
/// Endpoint de diagnóstico protegido. Retorna o tenant corrente resolvido a partir
/// do JWT. Usado para validar o fluxo de autenticação fim-a-fim antes de termos
/// endpoints de domínio reais (FASE 4).
/// </summary>
[ApiController]
[Route("api/v1/whoami")]
[Authorize]
public sealed class WhoAmIController : ControllerBase
{
    private readonly ICurrentTenant _currentTenant;

    public WhoAmIController(ICurrentTenant currentTenant)
    {
        _currentTenant = currentTenant;
    }

    [HttpGet]
    public IActionResult Get()
    {
        var tenantId = _currentTenant.Require();
        return Ok(new { tenantId = tenantId.ToString() });
    }
}
