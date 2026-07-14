using FlightStatus.Api.Models;

namespace FlightStatus.Api.Providers;

public sealed class QuickFlightFlightStatusProvider : IFlightStatusProvider
{
    public string ProviderName => "QuickFlight";

    public Task<ProviderFlightStatus?> GetStatusAsync(string flightNumber, DateOnly date, CancellationToken cancellationToken = default)
    {
        var response = flightNumber switch
        {
            "BA123" => new ProviderFlightStatus
            {
                ProviderName = ProviderName,
                FlightNumber = flightNumber,
                Date = date,
                Status = "OnTime",
                ScheduledDepartureUtc = new DateTimeOffset(2026, 7, 14, 10, 0, 0, TimeSpan.Zero),
                ActualDepartureUtc = new DateTimeOffset(2026, 7, 14, 10, 0, 0, TimeSpan.Zero),
                ScheduledArrivalUtc = new DateTimeOffset(2026, 7, 14, 14, 0, 0, TimeSpan.Zero),
                ActualArrivalUtc = new DateTimeOffset(2026, 7, 14, 14, 0, 0, TimeSpan.Zero),
                LastUpdatedUtc = new DateTimeOffset(2026, 7, 14, 10, 0, 0, TimeSpan.Zero)
            },
            "AA999" => new ProviderFlightStatus
            {
                ProviderName = ProviderName,
                FlightNumber = flightNumber,
                Date = date,
                Status = "Delayed",
                ScheduledDepartureUtc = new DateTimeOffset(2026, 7, 14, 16, 0, 0, TimeSpan.Zero),
                ActualDepartureUtc = new DateTimeOffset(2026, 7, 14, 17, 15, 0, TimeSpan.Zero),
                ScheduledArrivalUtc = new DateTimeOffset(2026, 7, 14, 20, 0, 0, TimeSpan.Zero),
                ActualArrivalUtc = new DateTimeOffset(2026, 7, 14, 20, 45, 0, TimeSpan.Zero),
                LastUpdatedUtc = new DateTimeOffset(2026, 7, 14, 9, 15, 0, TimeSpan.Zero)
            },
            _ => null
        };

        return Task.FromResult(response);
    }
}
