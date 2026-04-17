using System.Security.Claims;
using DocMind.Application.Tenancy;
using DocMind.Domain.Tenancy;

namespace DocMind.Api.Tenancy;

/// <summary>
/// Extrai o tenant da claim <c>tenant_id</c> do <see cref="ClaimsPrincipal"/>
/// da requisição corrente. O mapper do Keycloak
/// (<c>infra/keycloak/realm-export.json</c>, scope <c>docmind-tenant</c>)
/// garante que o claim sempre reflete o <c>sub</c> do usuário.
/// </summary>
internal sealed class HttpContextCurrentTenant : ICurrentTenant
{
    public const string ClaimName = "tenant_id";

    private readonly IHttpContextAccessor _accessor;

    public HttpContextCurrentTenant(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    public TenantId? TenantId
    {
        get
        {
            var user = _accessor.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            var raw = user.FindFirstValue(ClaimName);
            return string.IsNullOrWhiteSpace(raw)
                ? null
                : Domain.Tenancy.TenantId.Parse(raw);
        }
    }

    public bool IsAuthenticated => TenantId is not null;

    public TenantId Require()
    {
        return TenantId
            ?? throw new InvalidOperationException(
                "No authenticated tenant on current request. "
                    + "Callers must only invoke Require() inside authenticated endpoints."
            );
    }
}
