using System.Globalization;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FluentValidation;
using FluentValidation.AspNetCore;
using FlightStatus.Api;
using FlightStatus.Api.Models;
using FlightStatus.Api.Providers;
using FlightStatus.Api.Validation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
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

builder.Services.AddAuthentication("ApiKey")
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>("ApiKey", _ => { });

builder.Services.AddAuthorization();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddOpenTelemetry().WithTracing(tracerProviderBuilder =>
{
    tracerProviderBuilder
        .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("FlightStatus.Api"))
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddConsoleExporter()
        .AddOtlpExporter(options =>
        {
            options.Endpoint = new Uri(builder.Configuration.GetValue<string>("OpenTelemetry:Otlp:Endpoint") ?? "http://localhost:4317");
        });
});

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

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Flight Status API", Version = "v1" });
});

builder.Services.AddValidatorsFromAssemblyContaining<FlightStatusRequestValidator>();
builder.Services.AddFluentValidationAutoValidation();

builder.Services.AddSingleton<IFlightStatusProvider, AeroTrackFlightStatusProvider>();
builder.Services.AddSingleton<IFlightStatusProvider, QuickFlightFlightStatusProvider>();
builder.Services.AddSingleton<IFlightStatusService, FlightStatusService>();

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
   .Produces(StatusCodes.Status429TooManyRequests);

app.MapGet("/v1/flights/status", GetFlightStatusAsync)
   .WithName("GetFlightStatusV1")
   .Produces<FlightStatusResult>(StatusCodes.Status200OK)
   .ProducesValidationProblem()
   .Produces(StatusCodes.Status429TooManyRequests);

app.Run();

public partial class Program { }
