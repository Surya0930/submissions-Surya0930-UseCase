OpenTelemetry (OTLP) setup instructions
=====================================

This file shows a ready-to-apply set of changes to enable OpenTelemetry (traces + metrics) with an OTLP exporter in `FlightStatus.Api`.

Important: I could not reliably restore some OpenTelemetry SDK packages in this environment, so apply these changes locally where NuGet access is available.

1) Add NuGet package references to `FlightStatus.Api/FlightStatus.Api.csproj`

Add the following inside the `<ItemGroup>` for `PackageReference` (pick versions that match your environment):

```xml
    <PackageReference Include="OpenTelemetry.Extensions.Hosting" Version="1.5.0" />
    <PackageReference Include="OpenTelemetry.Instrumentation.AspNetCore" Version="1.0.0-rc9" />
    <PackageReference Include="OpenTelemetry.Instrumentation.Http" Version="1.0.0-rc9" />
    <PackageReference Include="OpenTelemetry.Exporter.OpenTelemetryProtocol" Version="1.5.0" />
    <PackageReference Include="OpenTelemetry.Exporter.Console" Version="1.5.0" />
```

2) Program.cs snippet (add near other `builder.Services` calls)

```csharp
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;

// configure OTLP endpoint from configuration or use default
var otlpEndpoint = builder.Configuration.GetValue<string>("OTLP:Endpoint") ?? "http://localhost:4317";

builder.Services.AddOpenTelemetryTracing(b =>
{
    b.SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("FlightStatus.Api"))
     .AddAspNetCoreInstrumentation()
     .AddHttpClientInstrumentation()
     .AddConsoleExporter()
     .AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint));
});

builder.Services.AddOpenTelemetryMetrics(b =>
{
    b.SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("FlightStatus.Api"))
     .AddAspNetCoreInstrumentation()
     .AddHttpClientInstrumentation()
     .AddConsoleExporter()
     .AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint));
});
```

3) Optional configuration (appsettings.json)

```json
"OTLP": {
  "Endpoint": "http://localhost:4317"
}
```

4) Run an OTLP-compatible collector locally for testing (example using OpenTelemetry Collector in Docker):

```bash
docker run --rm -p 4317:4317 -p 55681:55681 otel/opentelemetry-collector-contrib:latest
```

5) Test run

Start the API:

```powershell
dotnet run --project FlightStatus.Api/FlightStatus.Api.csproj --urls http://localhost:5000
```

You should see traces exported to the collector and console exporter output in logs.

Notes
- If your environment blocks specific package IDs, try installing the package versions from nuget.org locally or pick other recent stable versions. If you want, I can try applying these changes in the repo here but I previously hit NuGet resolution errors in this environment.
- If you'd like, I can create a patch that applies these exact lines to `Program.cs` and `FlightStatus.Api.csproj` for you to review and apply locally.
