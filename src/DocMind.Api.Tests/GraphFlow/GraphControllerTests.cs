using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DocMind.Api.Tests.TestAuth;
using DocMind.Api.Tests.UploadFlow;

namespace DocMind.Api.Tests.GraphFlow;

[Trait("Category", "Integration")]
[Collection("GraphFlow")]
public sealed class GraphControllerTests : IAsyncLifetime, IDisposable
{
    private readonly UploadApiFactory _factory = new();

    public Task InitializeAsync() => _factory.InitializeAsync();

    public Task DisposeAsync() => _factory.DisposeAsync();

    public void Dispose() => _factory.Dispose();

    private HttpClient Client(Guid tenantId)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            _factory.Tokens.Create(tenantId)
        );
        return client;
    }

    [Fact]
    public async Task Related_ForUnknownDocument_ReturnsEmptyList()
    {
        using var client = Client(Guid.NewGuid());

        using var response = await client.GetAsync($"/api/v1/documents/{Guid.NewGuid()}/related");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var list = await response.Content.ReadFromJsonAsync<List<SummaryDto>>();
        list.Should().NotBeNull().And.BeEmpty();
    }

    [Fact]
    public async Task Topics_WithoutData_ReturnsEmptyList()
    {
        using var client = Client(Guid.NewGuid());

        using var response = await client.GetAsync("/api/v1/topics");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var list = await response.Content.ReadFromJsonAsync<List<TopicDto>>();
        list.Should().NotBeNull().And.BeEmpty();
    }

    [Fact]
    public async Task Topics_WithoutAuth_Returns401()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/topics");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private sealed record SummaryDto(Guid DocumentId, string Title, double Score);

    private sealed record TopicDto(string Name, int MentionCount);
}
