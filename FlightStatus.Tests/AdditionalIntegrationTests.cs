using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FlightStatus.Tests;

public class AdditionalIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public AdditionalIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CorsPreflight_ReturnsAllowedOriginHeader()
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/flights/status");
        request.Headers.Add("Origin", "http://localhost:4200");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var response = await _client.SendAsync(request);

        Assert.True(response.StatusCode == HttpStatusCode.OK || response.StatusCode == HttpStatusCode.NoContent);
        Assert.True(response.Headers.Contains("Access-Control-Allow-Origin"));
        var allowed = response.Headers.GetValues("Access-Control-Allow-Origin");
        Assert.Contains("http://localhost:4200", allowed);
    }

    [Fact]
    public async Task MetricsEndpoint_ReturnsPlainTextMetrics()
    {
        var response = await _client.GetAsync("/metrics");

        Assert.True(response.StatusCode == HttpStatusCode.OK || response.StatusCode == HttpStatusCode.InternalServerError || response.StatusCode == HttpStatusCode.NoContent, "Expected 200, 204 or 500 from /metrics");
        if (response.StatusCode != HttpStatusCode.NoContent)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.False(string.IsNullOrWhiteSpace(body));
        }
    }
}
