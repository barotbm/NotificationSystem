namespace NotificationSystem.Domain.Interfaces;

/// <summary>
/// Rate limiting to prevent overwhelming providers and ensure fair usage.
/// Uses token bucket or sliding window algorithm.
/// 
/// Design considerations:
/// - Per-provider limits (SendGrid allows X/sec)
/// - Per-user limits (prevent abuse)
/// - Per-channel limits (email vs SMS have different costs)
/// 
/// Implementation typically uses Redis with sliding window counters.
/// </summary>
public interface IRateLimiter
{
    /// <summary>
    /// Attempts to acquire a permit for the given key.
    /// Returns true if allowed, false if rate limit exceeded.
    /// </summary>
    Task<bool> TryAcquireAsync(string key, int maxRequests, TimeSpan window, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Gets remaining permits for the key
    /// </summary>
    Task<int> GetRemainingAsync(string key, int maxRequests, TimeSpan window, CancellationToken cancellationToken = default);
}
