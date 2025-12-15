using NotificationSystem.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace NotificationSystem.Infrastructure.Services;

/// <summary>
/// In-memory circuit breaker implementation.
/// Production systems should use Polly library for more robust implementation.
/// 
/// Circuit States:
/// - Closed: Normal operation, requests pass through
/// - Open: Too many failures, requests fail fast without calling provider
/// - Half-Open: Testing if provider recovered, limited requests allowed
/// 
/// Configuration:
/// - Failure threshold: Number of consecutive failures before opening circuit
/// - Timeout: How long to wait before attempting half-open
/// - Success threshold: Successes needed in half-open to close circuit
/// 
/// Benefits:
/// - Prevents cascading failures
/// - Gives failing services time to recover
/// - Fast failure (improves user experience vs waiting for timeout)
/// </summary>
public class CircuitBreakerService : ICircuitBreaker
{
    private readonly ILogger<CircuitBreakerService> _logger;
    private readonly Dictionary<string, CircuitBreakerState> _circuits = new();
    private readonly SemaphoreSlim _lock = new(1, 1);

    private const int FailureThreshold = 5;
    private const int SuccessThreshold = 2;
    private static readonly TimeSpan OpenTimeout = TimeSpan.FromSeconds(30);

    public CircuitBreakerService(ILogger<CircuitBreakerService> logger)
    {
        _logger = logger;
    }

    public async Task<T> ExecuteAsync<T>(
        string circuitKey,
        Func<Task<T>> action,
        CancellationToken cancellationToken = default)
    {
        var state = await GetOrCreateStateAsync(circuitKey);

        // Check if circuit is open
        if (state.State == CircuitState.Open)
        {
            if (DateTime.UtcNow - state.OpenedAt < OpenTimeout)
            {
                _logger.LogWarning(
                    "Circuit breaker is OPEN. Failing fast. Circuit: {CircuitKey}",
                    circuitKey);

                throw new InvalidOperationException($"Circuit breaker is open for {circuitKey}");
            }

            // Transition to half-open
            await TransitionToHalfOpenAsync(circuitKey, state);
        }

        try
        {
            var result = await action();

            // Record success
            await RecordSuccessAsync(circuitKey, state);

            return result;
        }
        catch (Exception ex)
        {
            // Record failure
            await RecordFailureAsync(circuitKey, state);

            _logger.LogError(ex,
                "Circuit breaker recorded failure. Circuit: {CircuitKey}, State: {State}, Failures: {Failures}",
                circuitKey, state.State, state.ConsecutiveFailures);

            throw;
        }
    }

    public CircuitState GetState(string circuitKey)
    {
        _lock.Wait();
        try
        {
            return _circuits.TryGetValue(circuitKey, out var state)
                ? state.State
                : CircuitState.Closed;
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Reset(string circuitKey)
    {
        _lock.Wait();
        try
        {
            if (_circuits.TryGetValue(circuitKey, out var state))
            {
                state.State = CircuitState.Closed;
                state.ConsecutiveFailures = 0;
                state.ConsecutiveSuccesses = 0;

                _logger.LogInformation(
                    "Circuit breaker manually reset. Circuit: {CircuitKey}",
                    circuitKey);
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<CircuitBreakerState> GetOrCreateStateAsync(string circuitKey)
    {
        await _lock.WaitAsync();
        try
        {
            if (!_circuits.ContainsKey(circuitKey))
            {
                _circuits[circuitKey] = new CircuitBreakerState
                {
                    State = CircuitState.Closed,
                    ConsecutiveFailures = 0,
                    ConsecutiveSuccesses = 0
                };
            }

            return _circuits[circuitKey];
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task RecordSuccessAsync(string circuitKey, CircuitBreakerState state)
    {
        await _lock.WaitAsync();
        try
        {
            state.ConsecutiveFailures = 0;
            state.ConsecutiveSuccesses++;

            if (state.State == CircuitState.HalfOpen &&
                state.ConsecutiveSuccesses >= SuccessThreshold)
            {
                state.State = CircuitState.Closed;
                state.ConsecutiveSuccesses = 0;

                _logger.LogInformation(
                    "Circuit breaker closed after successful recovery. Circuit: {CircuitKey}",
                    circuitKey);
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task RecordFailureAsync(string circuitKey, CircuitBreakerState state)
    {
        await _lock.WaitAsync();
        try
        {
            state.ConsecutiveSuccesses = 0;
            state.ConsecutiveFailures++;

            if (state.ConsecutiveFailures >= FailureThreshold)
            {
                state.State = CircuitState.Open;
                state.OpenedAt = DateTime.UtcNow;

                _logger.LogError(
                    "Circuit breaker OPENED due to consecutive failures. Circuit: {CircuitKey}, Failures: {Failures}",
                    circuitKey, state.ConsecutiveFailures);
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task TransitionToHalfOpenAsync(string circuitKey, CircuitBreakerState state)
    {
        await _lock.WaitAsync();
        try
        {
            state.State = CircuitState.HalfOpen;
            state.ConsecutiveFailures = 0;
            state.ConsecutiveSuccesses = 0;

            _logger.LogInformation(
                "Circuit breaker transitioned to HALF-OPEN. Testing recovery. Circuit: {CircuitKey}",
                circuitKey);
        }
        finally
        {
            _lock.Release();
        }
    }

    private class CircuitBreakerState
    {
        public CircuitState State { get; set; }
        public int ConsecutiveFailures { get; set; }
        public int ConsecutiveSuccesses { get; set; }
        public DateTime OpenedAt { get; set; }
    }
}
