namespace FlightStatus.Api.Models;

public sealed class FlightStatusRequest
{
    public string FlightNumber { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
}
