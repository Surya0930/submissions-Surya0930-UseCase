using System.Text.Json.Serialization;

namespace FlightStatus.Api.Models;

public enum UnifiedFlightStatus
{
    OnTime,
    Delayed,
    Cancelled,
    Diverted,
    Unknown
}

public class FlightStatusResult
{
    public string FlightNumber { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public UnifiedFlightStatus Status { get; set; }
    public string StatusMessage { get; set; } = string.Empty;
    public DateTimeOffset? ScheduledDepartureUtc { get; set; }
    public DateTimeOffset? ActualDepartureUtc { get; set; }
    public DateTimeOffset? ScheduledArrivalUtc { get; set; }
    public DateTimeOffset? ActualArrivalUtc { get; set; }
    public string? Terminal { get; set; }
    public string? Gate { get; set; }
    public string? DelayReason { get; set; }
    public string Provider { get; set; } = string.Empty;
    public DateTimeOffset? LastUpdatedUtc { get; set; }
}

public sealed class ProviderFlightStatus
{
    public string ProviderName { get; set; } = string.Empty;
    public string FlightNumber { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public string? Status { get; set; }
    public DateTimeOffset? ScheduledDepartureUtc { get; set; }
    public DateTimeOffset? ActualDepartureUtc { get; set; }
    public DateTimeOffset? ScheduledArrivalUtc { get; set; }
    public DateTimeOffset? ActualArrivalUtc { get; set; }
    public string? Terminal { get; set; }
    public string? Gate { get; set; }
    public string? DelayReason { get; set; }
    public DateTimeOffset? LastUpdatedUtc { get; set; }
}
