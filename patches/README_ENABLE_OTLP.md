Apply this patch locally to enable OpenTelemetry (OTLP) tracing+metrics.

Files changed by the patch:
- FlightStatus.Api/FlightStatus.Api.csproj
- FlightStatus.Api/Program.cs (service registration snippet — see below)

How to apply
1) From the repository root run:

   git apply patches/enable-otlp.patch --check
   git apply patches/enable-otlp.patch

2) Then run restore and tests:

   dotnet restore
   dotnet test FlightStatus.Tests/FlightStatus.Tests.csproj

3) After restore succeeds, run the app and an OTLP collector (example):

   docker run --rm -p 4317:4317 otel/opentelemetry-collector-contrib:latest
   dotnet run --project FlightStatus.Api/FlightStatus.Api.csproj --urls http://localhost:5000

Program.cs snippet to insert (if you prefer to manually edit instead of patching)

Add these `using` lines near the top:

using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;

Add these service registrations after `builder.Services.AddHealthChecks();`:

builder.Services.AddOpenTelemetryTracing(b =>
{
    b.SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("FlightStatus.Api"))
     .AddAspNetCoreInstrumentation()
     .AddHttpClientInstrumentation()
     .AddConsoleExporter()
     .AddOtlpExporter(o => o.Endpoint = new Uri(builder.Configuration.GetValue<string>("OTLP:Endpoint") ?? "http://localhost:4317"));
});

builder.Services.AddOpenTelemetryMetrics(b =>
{
    b.SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("FlightStatus.Api"))
     .AddAspNetCoreInstrumentation()
     .AddHttpClientInstrumentation()
     .AddConsoleExporter()
     .AddOtlpExporter(o => o.Endpoint = new Uri(builder.Configuration.GetValue<string>("OTLP:Endpoint") ?? "http://localhost:4317"));
});

Notes
- Package versions in the patch are suggestions; if your environment restricts packages, pick compatible versions from nuget.org.
- If `git apply` fails, you can manually add the package references and the Program.cs snippet.
- After enabling OTLP, verify traces are visible in your collector (or console exporter logs).

If you'd like, I can also generate a fuller patch that updates `Program.cs` automatically; confirm and I'll add it.