using FlightStatus.Api.Models;
using FlightStatus.Api.Providers;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace FlightStatus.Tests;

public class FlightStatusServiceTests
{
    private static IFlightStatusCache CreateCache() => new FlightStatusCache(new MemoryCache(new MemoryCacheOptions()));

    [Fact]
    public async Task PrefersTheProviderWithTheLatestLastUpdatedTimestamp()
    {
        var providers = new IFlightStatusProvider[]
        {
            new StubProvider("AeroTrack", new ProviderFlightStatus
            {
                ProviderName = "AeroTrack",
                FlightNumber = "BA123",
                Date = new DateOnly(2026, 7, 14),
                Status = "Departed",
                LastUpdatedUtc = new DateTimeOffset(2026, 7, 14, 9, 30, 0, TimeSpan.Zero)
            }),
            new StubProvider("QuickFlight", new ProviderFlightStatus
            {
                ProviderName = "QuickFlight",
                FlightNumber = "BA123",
                Date = new DateOnly(2026, 7, 14),
                Status = "OnTime",
                LastUpdatedUtc = new DateTimeOffset(2026, 7, 14, 10, 0, 0, TimeSpan.Zero)
            })
        };

        var service = new FlightStatusService(providers, NullLogger<FlightStatusService>.Instance, CreateCache());

        var result = await service.GetStatusAsync("BA123", new DateOnly(2026, 7, 14));

        Assert.Equal(UnifiedFlightStatus.OnTime, result.Status);
        Assert.Equal("QuickFlight", result.Provider);
    }

    [Fact]
    public async Task ReturnsUnknownWhenNoProvidersRespond()
    {
        var providers = new IFlightStatusProvider[]
        {
            new StubProvider("AeroTrack", null),
            new StubProvider("QuickFlight", null)
        };

        var service = new FlightStatusService(providers, NullLogger<FlightStatusService>.Instance, CreateCache());

        var result = await service.GetStatusAsync("ZZ999", new DateOnly(2026, 7, 14));

        Assert.Equal(UnifiedFlightStatus.Unknown, result.Status);
        Assert.Equal("None", result.Provider);
        Assert.Equal("No providers returned a usable status.", result.StatusMessage);
    }

    [Fact]
    public async Task ReturnsCachedResultWhenProvidersAreUnavailable()
    {
        var cache = CreateCache();
        cache.Set("BA123", new DateOnly(2026, 7, 14), new FlightStatusResult
        {
            FlightNumber = "BA123",
            Date = "2026-07-14",
            Status = UnifiedFlightStatus.OnTime,
            StatusMessage = "Cached result",
            Provider = "CachedProvider",
            LastUpdatedUtc = new DateTimeOffset(2026, 7, 14, 10, 0, 0, TimeSpan.Zero)
        });

        var providers = new IFlightStatusProvider[]
        {
            new StubProvider("AeroTrack", null),
            new StubProvider("QuickFlight", null)
        };

        var service = new FlightStatusService(providers, NullLogger<FlightStatusService>.Instance, cache);

        var result = await service.GetStatusAsync("BA123", new DateOnly(2026, 7, 14));

        Assert.Equal(UnifiedFlightStatus.OnTime, result.Status);
        Assert.Equal("CachedProvider", result.Provider);
        Assert.Equal("Cached result", result.StatusMessage);
    }

    [Fact]
    public async Task MapsCancelledAndDelayedStatusesToTheUnifiedEnum()
    {
        var providers = new IFlightStatusProvider[]
        {
            new StubProvider("AeroTrack", new ProviderFlightStatus
            {
                ProviderName = "AeroTrack",
                FlightNumber = "AA999",
                Date = new DateOnly(2026, 7, 14),
                Status = "Cancelled",
                LastUpdatedUtc = new DateTimeOffset(2026, 7, 14, 8, 0, 0, TimeSpan.Zero)
            })
        };

        var service = new FlightStatusService(providers, NullLogger<FlightStatusService>.Instance, CreateCache());

        var result = await service.GetStatusAsync("AA999", new DateOnly(2026, 7, 14));

        Assert.Equal(UnifiedFlightStatus.Cancelled, result.Status);
        Assert.Equal("Flight will not operate.", result.StatusMessage);
    }

    private sealed class StubProvider : IFlightStatusProvider
    {
        private readonly ProviderFlightStatus? _response;

        public StubProvider(string providerName, ProviderFlightStatus? response)
        {
            ProviderName = providerName;
            _response = response;
        }

        public string ProviderName { get; }

        public Task<ProviderFlightStatus?> GetStatusAsync(string flightNumber, DateOnly date, CancellationToken cancellationToken = default)
            => Task.FromResult(_response);
    }
}
