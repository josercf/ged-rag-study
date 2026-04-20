using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace DocMind.Api.Tests.TestAuth;

/// <summary>
/// Fábrica de JWTs assinados por uma chave RSA gerada em memória, usada pelos
/// testes de integração. A chave pública correspondente é injetada no pipeline
/// de validação via <see cref="TestAuthWebApplicationFactory"/>, substituindo a
/// descoberta OIDC real do Keycloak.
/// </summary>
public sealed class TestTokenFactory : IDisposable
{
    public const string Issuer = "https://test-issuer.docmind.local/realms/docmind";
    public const string Audience = "docmind-api";
    public const string KeyId = "test-key";

    public RsaSecurityKey SigningKey { get; }
    private readonly RSA _rsa;
    private readonly SigningCredentials _credentials;

    public TestTokenFactory()
    {
        _rsa = RSA.Create(2048);
        SigningKey = new RsaSecurityKey(_rsa) { KeyId = KeyId };
        _credentials = new SigningCredentials(SigningKey, SecurityAlgorithms.RsaSha256);
    }

    public string Create(
        Guid tenantId,
        string? audience = null,
        string? issuer = null,
        TimeSpan? lifetime = null,
        Action<List<Claim>>? customize = null
    )
    {
        var claims = new List<Claim>
        {
            new("sub", tenantId.ToString()),
            new("tenant_id", tenantId.ToString()),
            new("preferred_username", $"user-{tenantId:N}"),
        };

        customize?.Invoke(claims);

        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer: issuer ?? Issuer,
            audience: audience ?? Audience,
            claims: claims,
            notBefore: now,
            expires: now.Add(lifetime ?? TimeSpan.FromMinutes(15)),
            signingCredentials: _credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string CreateExpired(Guid tenantId)
    {
        var claims = new List<Claim>
        {
            new("sub", tenantId.ToString()),
            new("tenant_id", tenantId.ToString()),
        };

        var past = DateTime.UtcNow.AddHours(-2);
        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            notBefore: past,
            expires: past.AddHours(1),
            signingCredentials: _credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string CreateWithoutTenantClaim(Guid sub)
    {
        return Create(sub, customize: claims => claims.RemoveAll(c => c.Type == "tenant_id"));
    }

    public void Dispose()
    {
        _rsa.Dispose();
    }
}
