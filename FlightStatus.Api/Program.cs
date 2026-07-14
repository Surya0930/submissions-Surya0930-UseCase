using System.Globalization;
using FlightStatus.Api.Models;
using FlightStatus.Api.Providers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLogging();
builder.Services.AddCors(options =>
{
    options.AddPolicy("default", policy =>
    {
        var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? ["http://localhost:4200"];
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddSingleton<IFlightStatusProvider, AeroTrackFlightStatusProvider>();
builder.Services.AddSingleton<IFlightStatusProvider, QuickFlightFlightStatusProvider>();
builder.Services.AddSingleton<IFlightStatusService, FlightStatusService>();

var app = builder.Build();

app.UseCors("default");

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/flights/status", async (string? flightNumber, string? date, IFlightStatusService flightStatusService) =>
{
    if (string.IsNullOrWhiteSpace(flightNumber))
    {
        return Results.BadRequest(new { message = "Flight number is required." });
    }

    if (string.IsNullOrWhiteSpace(date))
    {
        return Results.BadRequest(new { message = "Date is required." });
    }

    if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
    {
        return Results.BadRequest(new { message = "Date must be in yyyy-MM-dd format." });
    }

    var result = await flightStatusService.GetStatusAsync(flightNumber.Trim().ToUpperInvariant(), parsedDate);
    return Results.Ok(result);
});

app.Run();

public partial class Program { }
