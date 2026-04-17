using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DocMind.Api.Tests.TestAuth;

namespace DocMind.Api.Tests.Auth;

/// <summary>
/// Cenários de autenticação da API.
///
/// Mapeia requisitos:
///   AUTH-01  — todo endpoint não-/health exige JWT válido
///   AUTZ-01  — tenant_id extraído do token
///   Fallback — token sem claim tenant_id é recusado pela política default
/// </summary>
[Trait("Category", "Integration")]
public sealed class JwtAuthenticationTests : IClassFixture<TestAuthWebApplicationFactory>
{
    private readonly TestAuthWebApplicationFactory _factory;

    public JwtAuthenticationTests(TestAuthWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Health_IsAnonymous_ReturnsOk()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task WhoAmI_WithoutToken_Returns401()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/v1/whoami");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task WhoAmI_WithExpiredToken_Returns401()
    {
        using var client = _factory.CreateClient();
        var tenantId = Guid.NewGuid();
        var token = _factory.Tokens.CreateExpired(tenantId);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token
        );
        var response = await client.GetAsync("/api/v1/whoami");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task WhoAmI_WithWrongIssuer_Returns401()
    {
        using var client = _factory.CreateClient();
        var token = _factory.Tokens.Create(Guid.NewGuid(), issuer: "https://evil.local/realms/x");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token
        );
        var response = await client.GetAsync("/api/v1/whoami");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task WhoAmI_WithWrongAudience_Returns401()
    {
        using var client = _factory.CreateClient();
        var token = _factory.Tokens.Create(Guid.NewGuid(), audience: "other-api");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token
        );
        var response = await client.GetAsync("/api/v1/whoami");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task WhoAmI_WithoutTenantClaim_Returns403()
    {
        using var client = _factory.CreateClient();
        var token = _factory.Tokens.CreateWithoutTenantClaim(Guid.NewGuid());

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token
        );
        var response = await client.GetAsync("/api/v1/whoami");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task WhoAmI_WithValidToken_ReturnsTenantIdFromClaim()
    {
        using var client = _factory.CreateClient();
        var tenantId = Guid.NewGuid();
        var token = _factory.Tokens.Create(tenantId);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token
        );
        var response = await client.GetAsync("/api/v1/whoami");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<WhoAmIResponse>();
        payload.Should().NotBeNull();
        payload!.TenantId.Should().Be(tenantId.ToString());
    }

    private sealed record WhoAmIResponse(string TenantId);
}
