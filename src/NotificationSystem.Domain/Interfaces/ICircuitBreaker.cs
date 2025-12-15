namespace NotificationSystem.Domain.Interfaces;

/// <summary>
/// Circuit breaker pattern to prevent cascading failures.
/// When a provider fails repeatedly, circuit opens and requests fail fast.
/// 
/// States:
/// - Closed: Normal operation
/// - Open: Provider is down, fail fast
/// - Half-Open: Testing if provider recovered
/// 
/// Tradeoffs:
/// - Failure threshold: Lower = more sensitive, higher = more tolerant
/// - Timeout duration: Shorter = faster recovery detection, longer = less load during outage
/// </summary>
public interface ICircuitBreaker
{
    /// <summary>
    /// Executes action with circuit breaker protection
    /// </summary>
    Task<T> ExecuteAsync<T>(string circuitKey, Func<Task<T>> action, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Gets current circuit state
    /// </summary>
    CircuitState GetState(string circuitKey);
    
    /// <summary>
    /// Manually resets circuit (useful for operations)
    /// </summary>
    void Reset(string circuitKey);
}

public enum CircuitState
{
    Closed,
    Open,
    HalfOpen
}
