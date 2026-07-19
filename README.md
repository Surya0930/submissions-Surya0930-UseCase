# SkyRoute Flight Status

## Overview
This submission contains a full-stack flight status demo with:
- a .NET Minimal API backend at FlightStatus.Api
- an Angular frontend at flight-status-ui
- xUnit tests at FlightStatus.Tests

## Architecture
- The API endpoint is GET /flights/status?flightNumber={code}&date={yyyy-MM-dd}.
- Two deterministic stub providers, AeroTrack and QuickFlight, are injected via DI.
- A shared service normalises provider responses into a single unified result model.

## Assumptions
- Provider stubs are deterministic and hardcoded for a few example flights.
- The API returns `Unknown` when no provider returns usable data.
- The frontend calls the backend on `http://localhost:5000`.

## Run locally
1. Start the backend:
   - `dotnet run --project FlightStatus.Api/FlightStatus.Api.csproj --urls http://localhost:5000`
2. Start the frontend:
   - `cd flight-status-ui`
   - `npm start`
3. Open `http://localhost:4200`.

## API contract
- GET `/flights/status?flightNumber={code}&date={yyyy-MM-dd}`
- Requires HTTP header `X-Api-Key: demo-api-key`
- Returns 401 when the API key is missing or invalid
- Returns 400 for missing/invalid `flightNumber` or `date`

## Health and metrics
- GET `/health` returns a simple liveness response
- GET `/healthz` returns health check status
- GET `/metrics` returns Prometheus metrics

## Swagger UI
- Swagger UI is available at `http://localhost:5000`
- The OpenAPI document includes an API key security definition for `X-Api-Key`

## Configuration
- The sample API key is configured in `FlightStatus.Api/appsettings.json` as `demo-api-key`
- For production, override the API key using an environment variable: `ApiKey`
- OpenTelemetry OTLP exporter endpoint is configured under `OpenTelemetry:Otlp:Endpoint`

## Docker
- Build the API container:
  - `docker build -f Dockerfile -t flightstatus-api .`
- Run the API container:
  - `docker run -e ApiKey=demo-api-key -p 5000:80 flightstatus-api`

## Test locally
- `dotnet test FlightStatus.Tests/FlightStatus.Tests.csproj`

## Copilot usage
Copilot was used to scaffold the solution, implement the provider abstraction, write the Angular UI, and help resolve local build issues.

## AI model
Model used: GitHub Copilot (Raptor mini)

## Persistence
The backend now persists flight status provider data in a local SQLite database using EF Core. The app seeds sample flight data on first startup.

## Frontend tests
The Angular UI has component-level test coverage for status lookup success, validation failure, and network error handling.
