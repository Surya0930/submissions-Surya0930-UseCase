using FlightStatus.Api.Models;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;

namespace FlightStatus.Api.Providers;

public sealed class ResilientFlightStatusProviderDecorator : IFlightStatusProvider
{
    private readonly IFlightStatusProvider _inner;
    private readonly ILogger<ResilientFlightStatusProviderDecorator> _logger;
    private readonly AsyncRetryPolicy<ProviderFlightStatus?> _retryPolicy;
    private readonly AsyncCircuitBreakerPolicy _circuitBreakerPolicy;

    public string ProviderName => _inner.ProviderName;

    public ResilientFlightStatusProviderDecorator(IFlightStatusProvider inner, ILogger<ResilientFlightStatusProviderDecorator> logger)
    {
        _inner = inner;
        _logger = logger;

        _retryPolicy = Policy<ProviderFlightStatus?>
            .Handle<Exception>()
            .WaitAndRetryAsync(new[] { TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(400) }, (delegateResult, timespan, retryCount, _) =>
            {
                _logger.LogWarning(delegateResult.Exception, "Retry {RetryCount} for provider {ProviderName}", retryCount, ProviderName);
            });

        _circuitBreakerPolicy = Policy
            .Handle<Exception>()
            .CircuitBreakerAsync(
                2,
                TimeSpan.FromSeconds(15),
                onBreak: OnBreak,
                onReset: OnReset,
                onHalfOpen: OnHalfOpen);
    }

    public Task<ProviderFlightStatus?> GetStatusAsync(string flightNumber, DateOnly date, CancellationToken cancellationToken = default)
    {
        return _retryPolicy.ExecuteAsync(() => _circuitBreakerPolicy.ExecuteAsync(ct => _inner.GetStatusAsync(flightNumber, date, ct), cancellationToken));
    }

    private void OnBreak(Exception exception, TimeSpan timespan)
    {
        _logger.LogWarning(exception, "Circuit breaker opened for provider {ProviderName} for {Duration}ms", ProviderName, timespan.TotalMilliseconds);
    }

    private void OnReset()
    {
        _logger.LogInformation("Circuit breaker reset for provider {ProviderName}", ProviderName);
    }

    private void OnHalfOpen()
    {
        _logger.LogInformation("Circuit breaker half-open for provider {ProviderName}", ProviderName);
    }
}
