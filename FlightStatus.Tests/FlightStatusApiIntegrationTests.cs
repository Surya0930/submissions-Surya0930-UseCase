using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FlightStatus.Api.Models;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FlightStatus.Tests;

public class FlightStatusApiIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client;

    public FlightStatusApiIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    private static HttpRequestMessage CreateAuthorizedGetRequest(string uri)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Add("X-Api-Key", "demo-api-key");
        return request;
    }

    [Fact]
    public async Task HealthEndpointReturnsOk()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal("ok", body!["status"]);
    }

    [Fact]
    public async Task HealthCheckEndpointReturnsHealthyStatus()
    {
        var response = await _client.GetAsync("/healthz");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal("Healthy", body!["status"]);
    }

    [Fact]
    public async Task ReturnsBadRequestWhenFlightNumberIsMissing()
    {
        var request = CreateAuthorizedGetRequest("/flights/status?date=2026-07-14");
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal("Flight number is required.", body!["message"]);
    }

    [Fact]
    public async Task ReturnsBadRequestWhenDateIsMissing()
    {
        var request = CreateAuthorizedGetRequest("/flights/status?flightNumber=BA123");
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal("Date is required.", body!["message"]);
    }

    [Fact]
    public async Task ReturnsBadRequestWhenDateIsInvalid()
    {
        var request = CreateAuthorizedGetRequest("/flights/status?flightNumber=BA123&date=14-07-2026");
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal("Date must be in yyyy-MM-dd format.", body!["message"]);
    }

    [Fact]
    public async Task TrimsAndNormalizesFlightNumberForLookup()
    {
        var request = CreateAuthorizedGetRequest("/flights/status?flightNumber=%20ba123%20&date=2026-07-14");
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("X-Request-ID"));

        var body = await response.Content.ReadFromJsonAsync<FlightStatusResult>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal("BA123", body!.FlightNumber);
        Assert.Equal(UnifiedFlightStatus.OnTime, body.Status);
    }

    [Fact]
    public async Task ReturnsFlightStatusForKnownFlight()
    {
        var request = CreateAuthorizedGetRequest("/flights/status?flightNumber=BA123&date=2026-07-14");
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<FlightStatusResult>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal("BA123", body!.FlightNumber);
        Assert.Equal(UnifiedFlightStatus.OnTime, body.Status);
        Assert.Equal("QuickFlight", body.Provider);
    }

    [Fact]
    public async Task ReturnsUnauthorizedWhenApiKeyIsMissing()
    {
        var response = await _client.GetAsync("/flights/status?flightNumber=BA123&date=2026-07-14");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SwaggerDocumentIncludesApiKeySecurityDefinition()
    {
        var response = await _client.GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(content);
        var root = document.RootElement;

        Assert.True(root.TryGetProperty("components", out var components));
        Assert.True(components.TryGetProperty("securitySchemes", out var securitySchemes));
        Assert.True(securitySchemes.TryGetProperty("ApiKey", out var apiKeyDefinition));
        Assert.Equal("apiKey", apiKeyDefinition.GetProperty("type").GetString());
        Assert.Equal("X-Api-Key", apiKeyDefinition.GetProperty("name").GetString());
    }
}
