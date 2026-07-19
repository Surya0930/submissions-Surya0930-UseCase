using Microsoft.EntityFrameworkCore;

namespace FlightStatus.Api.Data;

public sealed class FlightStatusDbContext : DbContext
{
    public FlightStatusDbContext(DbContextOptions<FlightStatusDbContext> options)
        : base(options)
    {
    }

    public DbSet<FlightStatusData> FlightStatuses { get; set; } = null!;
}
