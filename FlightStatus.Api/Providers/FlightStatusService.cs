using FlightStatus.Api.Models;

namespace FlightStatus.Api.Providers;

public interface IFlightStatusService
{
    Task<FlightStatusResult> GetStatusAsync(string flightNumber, DateOnly date, CancellationToken cancellationToken = default);
}

public sealed class FlightStatusService : IFlightStatusService
{
    private readonly IEnumerable<IFlightStatusProvider> _providers;
    private readonly ILogger<FlightStatusService> _logger;
    private readonly IFlightStatusCache _cache;

    public FlightStatusService(IEnumerable<IFlightStatusProvider> providers, ILogger<FlightStatusService> logger, IFlightStatusCache cache)
    {
        _providers = providers;
        _logger = logger;
        _cache = cache;
    }

    public async Task<FlightStatusResult> GetStatusAsync(string flightNumber, DateOnly date, CancellationToken cancellationToken = default)
    {
        if (_cache.TryGet(flightNumber, date, out var cachedResult))
        {
            _logger.LogDebug("Cache hit for flight {FlightNumber} on {Date}", flightNumber, date);
            return cachedResult;
        }

        var responses = new List<ProviderFlightStatus>();

        foreach (var provider in _providers)
        {
            try
            {
                var response = await provider.GetStatusAsync(flightNumber, date, cancellationToken);
                if (response is not null)
                {
                    responses.Add(response);
                }
                else
                {
                    _logger.LogInformation("{ProviderName} returned no usable status for {FlightNumber} on {Date}", provider.ProviderName, flightNumber, date);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "{ProviderName} failed for {FlightNumber} on {Date}", provider.ProviderName, flightNumber, date);
            }
        }

        if (responses.Count == 0)
        {
            if (_cache.TryGet(flightNumber, date, out cachedResult))
            {
                _logger.LogWarning("No providers responded, returning stale cache for {FlightNumber} on {Date}", flightNumber, date);
                return cachedResult;
            }

            return new FlightStatusResult
            {
                FlightNumber = flightNumber,
                Date = date.ToString("yyyy-MM-dd"),
                Status = UnifiedFlightStatus.Unknown,
                StatusMessage = "No providers returned a usable status.",
                Provider = "None",
                LastUpdatedUtc = DateTimeOffset.UtcNow
            };
        }

        var selected = responses.OrderByDescending(r => r.LastUpdatedUtc ?? DateTimeOffset.MinValue).First();
        var result = Normalize(selected, flightNumber, date);

        _cache.Set(flightNumber, date, result);
        return result;
    }

    private static FlightStatusResult Normalize(ProviderFlightStatus providerStatus, string flightNumber, DateOnly date)
    {
        var normalizedStatus = providerStatus.Status?.ToLowerInvariant() switch
        {
            "ontime" => UnifiedFlightStatus.OnTime,
            "departed" => UnifiedFlightStatus.OnTime,
            "delayed" => UnifiedFlightStatus.Delayed,
            "cancelled" => UnifiedFlightStatus.Cancelled,
            "diverted" => UnifiedFlightStatus.Diverted,
            _ => UnifiedFlightStatus.Unknown
        };

        var statusMessage = normalizedStatus switch
        {
            UnifiedFlightStatus.OnTime => "Flight is operating within 15 minutes of schedule.",
            UnifiedFlightStatus.Delayed => "Flight is operating beyond 15 minutes of schedule.",
            UnifiedFlightStatus.Cancelled => "Flight will not operate.",
            UnifiedFlightStatus.Diverted => "Flight landed at a different airport.",
            _ => "Provider returned no usable status."
        };

        return new FlightStatusResult
        {
            FlightNumber = flightNumber,
            Date = date.ToString("yyyy-MM-dd"),
            Status = normalizedStatus,
            StatusMessage = statusMessage,
            ScheduledDepartureUtc = providerStatus.ScheduledDepartureUtc,
            ActualDepartureUtc = providerStatus.ActualDepartureUtc,
            ScheduledArrivalUtc = providerStatus.ScheduledArrivalUtc,
            ActualArrivalUtc = providerStatus.ActualArrivalUtc,
            Terminal = providerStatus.Terminal,
            Gate = providerStatus.Gate,
            DelayReason = providerStatus.DelayReason,
            Provider = providerStatus.ProviderName,
            LastUpdatedUtc = providerStatus.LastUpdatedUtc
        };
    }
}
