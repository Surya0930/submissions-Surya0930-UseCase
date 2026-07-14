# Flight Status Spec

## Overview
The solution provides a Flight Status lookup feature for support agents. A request with a flight number and date calls two deterministic stub providers, normalises their responses into a unified model, and returns a single result.

## API Contract
GET /flights/status?flightNumber={code}&date={yyyy-MM-dd}

### Request validation
- `flightNumber` is required.
- `date` is required and must be parseable as `yyyy-MM-dd`.
- If either value is missing or invalid, the API returns HTTP 400 with a validation message.

### Response model
```json
{
  "flightNumber": "BA123",
  "date": "2026-07-14",
  "status": "OnTime",
  "statusMessage": "Flight is operating within 15 minutes of schedule.",
  "scheduledDepartureUtc": "2026-07-14T10:00:00Z",
  "actualDepartureUtc": "2026-07-14T10:05:00Z",
  "scheduledArrivalUtc": "2026-07-14T14:00:00Z",
  "actualArrivalUtc": "2026-07-14T14:10:00Z",
  "terminal": "T2",
  "gate": "A12",
  "delayReason": "Weather",
  "provider": "AeroTrack",
  "lastUpdatedUtc": "2026-07-14T09:55:00Z"
}
```

## Unified status enum
- `OnTime`
- `Delayed`
- `Cancelled`
- `Diverted`
- `Unknown`

## Provider abstraction
- Interface: `IFlightStatusProvider`
- Responsibilities:
  - Fetch a status for a given flight number and date.
  - Return either a provider-specific result or `null` when no usable data is available.
- Implementations:
  - `AeroTrackFlightStatusProvider`
  - `QuickFlightFlightStatusProvider`
- Providers are injected into the endpoint via dependency injection.

## Normalisation rules
- AeroTrack returns verbose data with provider-specific field names.
- QuickFlight returns a minimal payload.
- The normalisation layer converts both to the unified `FlightStatusResult` model.
- When both providers return a result, the result with the later `lastUpdatedUtc` wins.
- When only one provider responds, use that result.
- When neither responds, return `Unknown` with an explanatory message.

## Data model design
- `FlightStatusResult` contains the unified status, times, terminal/gate, delay reason, provider, and message.
- `ProviderFlightStatus` is the provider-specific shape used internally by the providers.

## Testing scope
- Unit tests cover provider selection, status normalisation, and the fallback behaviour for no-provider responses.
