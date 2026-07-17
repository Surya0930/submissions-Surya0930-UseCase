using System.Net;
using System.Net.Http.Json;
using FlightStatus.Api.Models;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FlightStatus.Tests;

public class FlightStatusApiIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public FlightStatusApiIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task HealthEndpointReturnsOk()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.NotNull(body);
        Assert.Equal("ok", body!["status"]);
    }

    [Fact]
    public async Task HealthCheckEndpointReturnsHealthyStatus()
    {
        var response = await _client.GetAsync("/healthz");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.NotNull(body);
        Assert.Equal("Healthy", body!["status"]);
    }

    [Fact]
    public async Task ReturnsBadRequestWhenFlightNumberIsMissing()
    {
        var response = await _client.GetAsync("/flights/status?date=2026-07-14");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.NotNull(body);
        Assert.Equal("Flight number is required.", body!["message"]);
    }

    [Fact]
    public async Task ReturnsBadRequestWhenDateIsMissing()
    {
        var response = await _client.GetAsync("/flights/status?flightNumber=BA123");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.NotNull(body);
        Assert.Equal("Date is required.", body!["message"]);
    }

    [Fact]
    public async Task ReturnsBadRequestWhenDateIsInvalid()
    {
        var response = await _client.GetAsync("/flights/status?flightNumber=BA123&date=14-07-2026");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.NotNull(body);
        Assert.Equal("Date must be in yyyy-MM-dd format.", body!["message"]);
    }

    [Fact]
    public async Task TrimsAndNormalizesFlightNumberForLookup()
    {
        var response = await _client.GetAsync("/flights/status?flightNumber=%20ba123%20&date=2026-07-14");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("X-Request-ID"));

        var body = await response.Content.ReadFromJsonAsync<FlightStatusResult>();
        Assert.NotNull(body);
        Assert.Equal("BA123", body!.FlightNumber);
        Assert.Equal(UnifiedFlightStatus.OnTime, body.Status);
    }

    [Fact]
    public async Task ReturnsFlightStatusForKnownFlight()
    {
        var response = await _client.GetAsync("/flights/status?flightNumber=BA123&date=2026-07-14");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<FlightStatusResult>();
        Assert.NotNull(body);
        Assert.Equal("BA123", body!.FlightNumber);
        Assert.Equal(UnifiedFlightStatus.OnTime, body.Status);
        Assert.Equal("QuickFlight", body.Provider);
    }
}
