using FlightStatus.Api.Models;
using Microsoft.Extensions.Caching.Memory;

namespace FlightStatus.Api.Providers;

public interface IFlightStatusCache
{
    bool TryGet(string flightNumber, DateOnly date, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out FlightStatusResult result);
    void Set(string flightNumber, DateOnly date, FlightStatusResult result);
}

public sealed class FlightStatusCache : IFlightStatusCache
{
    private const int CacheDurationMinutes = 5;
    private readonly IMemoryCache _memoryCache;

    public FlightStatusCache(IMemoryCache memoryCache)
    {
        _memoryCache = memoryCache;
    }

    public bool TryGet(string flightNumber, DateOnly date, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out FlightStatusResult result)
    {
        return _memoryCache.TryGetValue(BuildCacheKey(flightNumber, date), out result);
    }

    public void Set(string flightNumber, DateOnly date, FlightStatusResult result)
    {
        _memoryCache.Set(BuildCacheKey(flightNumber, date), result, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(CacheDurationMinutes)
        });
    }

    private static string BuildCacheKey(string flightNumber, DateOnly date)
        => $"flightstatus:{flightNumber}:{date:yyyy-MM-dd}";
}
