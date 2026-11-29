using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
namespace FleetOps.Api.Tests;

/// <summary><c>GET /health</c> returns <c>200</c> with status ok; the Compose healthcheck depends on it.</summary>
public sealed class HealthEndpointTests(FleetOpsApiFactory factory)
    : IClassFixture<FleetOpsApiFactory>
{
    [Fact]
    public async Task Get_health_returns_200_with_status_ok()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health", cts.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(cts.Token);
        Assert.Equal("ok", body.GetProperty("status").GetString());
    }
}
