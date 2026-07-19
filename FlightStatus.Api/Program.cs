using System.Globalization;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FluentValidation;
using FluentValidation.AspNetCore;
using FlightStatus.Api;
using FlightStatus.Api.Models;
using FlightStatus.Api.Providers;
using FlightStatus.Api.Validation;
using FlightStatus.Api.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using OpenTelemetry;
using OpenTelemetry.Instrumentation.AspNetCore;
using OpenTelemetry.Instrumentation.Http;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Polly;
using Prometheus;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, lc) => lc
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console());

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

builder.Services.AddMemoryCache();
builder.Services.AddHealthChecks();

builder.Services.AddDbContext<FlightStatusDbContext>(options =>
{
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=flightstatus.db");
});

builder.Services.AddScoped<DatabaseFlightStatusProvider>();
builder.Services.AddScoped<IFlightStatusProvider>(sp =>
{
    var inner = sp.GetRequiredService<DatabaseFlightStatusProvider>();
    var logger = sp.GetRequiredService<ILogger<ResilientFlightStatusProviderDecorator>>();
    return new ResilientFlightStatusProviderDecorator(inner, logger);
});

builder.Services.AddAuthentication("ApiKey")
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>("ApiKey", _ => { });

builder.Services.AddAuthorization();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddOpenTelemetry().ConfigureResource(resource => resource.AddService("FlightStatus.Api"))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddConsoleExporter()
        .AddOtlpExporter(options =>
        {
            options.Endpoint = new Uri(builder.Configuration.GetValue<string>("OpenTelemetry:Otlp:Endpoint") ?? "http://localhost:4317");
        }));

builder.Configuration.AddEnvironmentVariables();

builder.Services.AddOptions<FlightStatusOptions>()
    .Bind(builder.Configuration)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddRateLimiter(options =>
{
    var permitLimit = builder.Configuration.GetValue<int?>("RateLimiting:PermitLimit") ?? 20;
    var windowSeconds = builder.Configuration.GetValue<int?>("RateLimiting:WindowSeconds") ?? 60;
    var queueLimit = builder.Configuration.GetValue<int?>("RateLimiting:QueueLimit") ?? 5;

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromSeconds(windowSeconds),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = queueLimit
            }));

    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

const string ApiKeyHeaderName = "X-Api-Key";

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Flight Status API", Version = "v1" });

    var apiKeyScheme = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Name = ApiKeyHeaderName,
        Description = "API key required to access protected endpoints."
    };

    c.AddSecurityDefinition("ApiKey", apiKeyScheme);
    c.AddSecurityRequirement(_ => new OpenApiSecurityRequirement
    {
        { new OpenApiSecuritySchemeReference("ApiKey", null, null), new List<string>() }
    });
});

builder.Services.AddValidatorsFromAssemblyContaining<FlightStatusRequestValidator>();
builder.Services.AddFluentValidationAutoValidation();

builder.Services.AddScoped<IFlightStatusCache, FlightStatusCache>();
builder.Services.AddScoped<IFlightStatusService, FlightStatusService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseCors("default");
app.UseSerilogRequestLogging();
app.UseAuthentication();
app.UseAuthorization();

app.Use(async (context, next) =>
{
    if (!context.Response.Headers.ContainsKey("X-Request-ID"))
    {
        context.Response.Headers["X-Request-ID"] = Guid.NewGuid().ToString();
    }

    await next();
});

app.UseRateLimiter();
app.UseHttpMetrics();
app.UseMetricServer();

app.UseExceptionHandler(exceptionHandlerApp =>
{
    exceptionHandlerApp.Run(async context =>
    {
        context.Response.ContentType = "application/problem+json";

        var exception = context.Features.Get<IExceptionHandlerPathFeature>()?.Error;

        if (exception is ValidationException validationException)
        {
            var errors = validationException.Errors
                .GroupBy(error => error.PropertyName)
                .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).Distinct().ToArray());

            var validationProblemDetails = new ValidationProblemDetails(errors)
            {
                Title = "Validation failed",
                Status = StatusCodes.Status400BadRequest,
                Type = "https://tools.ietf.org/html/rfc7231#section-6.5.1"
            };

            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(validationProblemDetails);
            return;
        }

        var problemDetails = new ProblemDetails
        {
            Title = "An unexpected error occurred while processing the request.",
            Status = StatusCodes.Status500InternalServerError,
            Detail = exception?.Message
        };

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(problemDetails);
    });
});

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Flight Status API V1");
    c.RoutePrefix = string.Empty;
});

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<FlightStatusDbContext>();
    dbContext.Database.EnsureCreated();

    if (!dbContext.FlightStatuses.Any())
    {
        dbContext.FlightStatuses.AddRange(
            new FlightStatusData
            {
                ProviderName = "AeroTrack",
                FlightNumber = "BA123",
                Date = "2026-07-14",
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
            new FlightStatusData
            {
                ProviderName = "QuickFlight",
                FlightNumber = "BA123",
                Date = "2026-07-14",
                Status = "OnTime",
                ScheduledDepartureUtc = new DateTimeOffset(2026, 7, 14, 10, 0, 0, TimeSpan.Zero),
                ActualDepartureUtc = new DateTimeOffset(2026, 7, 14, 10, 0, 0, TimeSpan.Zero),
                ScheduledArrivalUtc = new DateTimeOffset(2026, 7, 14, 14, 0, 0, TimeSpan.Zero),
                ActualArrivalUtc = new DateTimeOffset(2026, 7, 14, 14, 0, 0, TimeSpan.Zero),
                LastUpdatedUtc = new DateTimeOffset(2026, 7, 14, 10, 0, 0, TimeSpan.Zero)
            },
            new FlightStatusData
            {
                ProviderName = "AeroTrack",
                FlightNumber = "AA999",
                Date = "2026-07-14",
                Status = "Cancelled",
                ScheduledDepartureUtc = new DateTimeOffset(2026, 7, 14, 16, 0, 0, TimeSpan.Zero),
                ScheduledArrivalUtc = new DateTimeOffset(2026, 7, 14, 20, 0, 0, TimeSpan.Zero),
                Terminal = "T1",
                Gate = "B5",
                LastUpdatedUtc = new DateTimeOffset(2026, 7, 14, 8, 30, 0, TimeSpan.Zero)
            },
            new FlightStatusData
            {
                ProviderName = "QuickFlight",
                FlightNumber = "AA999",
                Date = "2026-07-14",
                Status = "Delayed",
                ScheduledDepartureUtc = new DateTimeOffset(2026, 7, 14, 16, 0, 0, TimeSpan.Zero),
                ActualDepartureUtc = new DateTimeOffset(2026, 7, 14, 17, 15, 0, TimeSpan.Zero),
                ScheduledArrivalUtc = new DateTimeOffset(2026, 7, 14, 20, 0, 0, TimeSpan.Zero),
                ActualArrivalUtc = new DateTimeOffset(2026, 7, 14, 20, 45, 0, TimeSpan.Zero),
                LastUpdatedUtc = new DateTimeOffset(2026, 7, 14, 9, 15, 0, TimeSpan.Zero)
            });

        dbContext.SaveChanges();
    }
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }))
   .WithName("HealthCheck");

app.MapHealthChecks("/healthz", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { status = report.Status.ToString() });
    }
});

static async Task<IResult> GetFlightStatusAsync(
    string? flightNumber,
    string? date,
    IValidator<FlightStatusRequest> validator,
    IFlightStatusService flightStatusService)
{
    var request = new FlightStatusRequest
    {
        FlightNumber = flightNumber?.Trim() ?? string.Empty,
        Date = date?.Trim() ?? string.Empty
    };

    var validationResult = await validator.ValidateAsync(request);
    if (!validationResult.IsValid)
    {
        var firstErrorMessage = validationResult.Errors
            .Select(error => error.ErrorMessage)
            .FirstOrDefault() ?? "Invalid request.";

        return Results.BadRequest(new { message = firstErrorMessage });
    }

    var parsedDate = DateOnly.ParseExact(request.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    var normalizedFlightNumber = request.FlightNumber.ToUpperInvariant();

    var result = await flightStatusService.GetStatusAsync(normalizedFlightNumber, parsedDate);
    return Results.Ok(result);
}

app.MapGet("/flights/status", GetFlightStatusAsync)
   .WithName("GetFlightStatus")
   .Produces<FlightStatusResult>(StatusCodes.Status200OK)
   .ProducesValidationProblem()
   .Produces(StatusCodes.Status401Unauthorized)
   .Produces(StatusCodes.Status429TooManyRequests)
   .RequireAuthorization();

app.MapGet("/v1/flights/status", GetFlightStatusAsync)
   .WithName("GetFlightStatusV1")
   .Produces<FlightStatusResult>(StatusCodes.Status200OK)
   .ProducesValidationProblem()
   .Produces(StatusCodes.Status401Unauthorized)
   .Produces(StatusCodes.Status429TooManyRequests)
   .RequireAuthorization();

app.Run();

public partial class Program { }
