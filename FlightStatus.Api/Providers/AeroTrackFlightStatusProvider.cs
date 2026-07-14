using FlightStatus.Api.Models;

namespace FlightStatus.Api.Providers;

public sealed class AeroTrackFlightStatusProvider : IFlightStatusProvider
{
    public string ProviderName => "AeroTrack";

    public Task<ProviderFlightStatus?> GetStatusAsync(string flightNumber, DateOnly date, CancellationToken cancellationToken = default)
    {
        var response = flightNumber switch
        {
            "BA123" => new ProviderFlightStatus
            {
                ProviderName = ProviderName,
                FlightNumber = flightNumber,
                Date = date,
                Status = "Departed",
                ScheduledDepartureUtc = new DateTimeOffset(2026, 7, 14, 10, 0, 0, TimeSpan.Zero),
                ActualDepartureUtc = new DateTimeOffset(2026, 7, 14, 10, 5, 0, TimeSpan.Zero),
                ScheduledArrivalUtc = new DateTimeOffset(2026, 7, 14, 14, 0, 0, TimeSpan.Zero),
                ActualArrivalUtc = new DateTimeOffset(2026, 7, 14, 14, 10, 0, TimeSpan.Zero),
                Terminal = "T2",
                Gate = "A12",
                DelayReason = "Weather",
                LastUpdatedUtc = new DateTimeOffset(2026, 7, 14, 9, 55, 0, TimeSpan.Zero)
            },
            "AA999" => new ProviderFlightStatus
            {
                ProviderName = ProviderName,
                FlightNumber = flightNumber,
                Date = date,
                Status = "Cancelled",
                ScheduledDepartureUtc = new DateTimeOffset(2026, 7, 14, 16, 0, 0, TimeSpan.Zero),
                ActualDepartureUtc = null,
                ScheduledArrivalUtc = new DateTimeOffset(2026, 7, 14, 20, 0, 0, TimeSpan.Zero),
                ActualArrivalUtc = null,
                Terminal = "T1",
                Gate = "B5",
                DelayReason = null,
                LastUpdatedUtc = new DateTimeOffset(2026, 7, 14, 8, 30, 0, TimeSpan.Zero)
            },
            _ => null
        };

        return Task.FromResult(response);
    }
}
