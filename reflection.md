# Reflection

## What I implemented
- A .NET Minimal API with a GET /flights/status endpoint.
- Two deterministic stub providers: AeroTrack and QuickFlight.
- A normalisation layer that maps both to the unified `UnifiedFlightStatus` enum and selects the provider with the latest `lastUpdatedUtc` when both respond.
- An Angular frontend that searches by flight number and date and renders a status card with coloured status states.

## What I fixed
- Simplified the API startup by removing Swagger dependencies that were incompatible with the current local SDK environment.
- Verified the backend endpoint and UI build locally.

## What I would change next
- Add richer provider-specific fixtures and more comprehensive error handling.
- Add API integration tests for the endpoint contract.
