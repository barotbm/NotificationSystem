namespace NotificationSystem.Domain.Entities;

/// <summary>
/// Ensures idempotency for notification processing.
/// Stored in Redis with TTL for fast lookups and automatic cleanup.
/// Key Design: IdempotencyKey -> ProcessingResult mapping
/// </summary>
public class IdempotencyRecord
{
    public string IdempotencyKey { get; init; } = string.Empty;
    public Guid NotificationId { get; init; }
    public DateTime ProcessedAt { get; init; }
    public bool IsSuccess { get; init; }
    public string? ErrorMessage { get; init; }
    
    /// <summary>
    /// TTL in seconds - typically 24-48 hours.
    /// Tradeoff: Longer TTL = more memory, shorter TTL = risk of duplicate processing
    /// </summary>
    public int TtlSeconds { get; init; } = 86400; // 24 hours default
}
