using FlightStatus.Api.Data;
using FlightStatus.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace FlightStatus.Api.Providers;

public sealed class DatabaseFlightStatusProvider : IFlightStatusProvider
{
    private readonly FlightStatusDbContext _dbContext;

    public string ProviderName => "DatabaseProvider";

    public DatabaseFlightStatusProvider(FlightStatusDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ProviderFlightStatus?> GetStatusAsync(string flightNumber, DateOnly date, CancellationToken cancellationToken = default)
    {
        var dateString = date.ToString("yyyy-MM-dd");
        var row = await _dbContext.FlightStatuses
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.FlightNumber == flightNumber && x.Date == dateString, cancellationToken);

        if (row is null)
        {
            return null;
        }

        return new ProviderFlightStatus
        {
            ProviderName = row.ProviderName,
            FlightNumber = row.FlightNumber,
            Date = date,
            Status = row.Status,
            ScheduledDepartureUtc = row.ScheduledDepartureUtc,
            ActualDepartureUtc = row.ActualDepartureUtc,
            ScheduledArrivalUtc = row.ScheduledArrivalUtc,
            ActualArrivalUtc = row.ActualArrivalUtc,
            Terminal = row.Terminal,
            Gate = row.Gate,
            DelayReason = row.DelayReason,
            LastUpdatedUtc = row.LastUpdatedUtc
        };
    }
}
