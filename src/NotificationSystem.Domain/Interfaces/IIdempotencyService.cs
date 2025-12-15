using NotificationSystem.Domain.Entities;

namespace NotificationSystem.Domain.Interfaces;

/// <summary>
/// Ensures idempotent processing of notifications.
/// Critical for preventing duplicate sends in at-least-once delivery systems.
/// 
/// Tradeoffs:
/// - Redis storage: Fast but requires separate infrastructure
/// - DB storage: Slower but uses existing infrastructure
/// - TTL: Shorter = less memory, longer = better deduplication
/// </summary>
public interface IIdempotencyService
{
    /// <summary>
    /// Attempts to acquire idempotency lock.
    /// Returns false if already processed, true if this is the first processing attempt.
    /// </summary>
    Task<bool> TryAcquireLockAsync(string idempotencyKey, Guid notificationId, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Records successful processing result
    /// </summary>
    Task RecordSuccessAsync(string idempotencyKey, Guid notificationId, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Records failed processing result
    /// </summary>
    Task RecordFailureAsync(string idempotencyKey, Guid notificationId, string errorMessage, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Checks if already processed
    /// </summary>
    Task<IdempotencyRecord?> GetRecordAsync(string idempotencyKey, CancellationToken cancellationToken = default);
}
