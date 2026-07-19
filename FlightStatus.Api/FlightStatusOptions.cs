using System.ComponentModel.DataAnnotations;

namespace FlightStatus.Api;

public sealed class FlightStatusOptions
{
    [Required]
    public string ApiKey { get; set; } = string.Empty;
}
