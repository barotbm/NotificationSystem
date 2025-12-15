namespace NotificationSystem.Domain.Entities;

/// <summary>
/// Core domain entity representing a notification to be delivered.
/// Immutable after creation to ensure consistency across distributed systems.
/// </summary>
public class Notification
{
    public Guid Id { get; init; }
    public string UserId { get; init; } = string.Empty;
    public NotificationChannel Channel { get; init; }
    public string Recipient { get; init; } = string.Empty; // Email, phone, device token
    public string Subject { get; init; } = string.Empty;
    public string Body { get; init; } = string.Empty;
    public Dictionary<string, string> Metadata { get; init; } = new();
    
    /// <summary>
    /// IdempotencyKey ensures at-most-once processing.
    /// Even with at-least-once delivery, we process only once.
    /// </summary>
    public string IdempotencyKey { get; init; } = string.Empty;
    
    public DateTime ScheduledAt { get; init; }
    public DateTime? SentAt { get; set; }
    public NotificationStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    
    /// <summary>
    /// CorrelationId for distributed tracing across services
    /// </summary>
    public string CorrelationId { get; init; } = string.Empty;
    
    public int RetryCount { get; set; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; set; }

    public void MarkAsSent()
    {
        Status = NotificationStatus.Sent;
        SentAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
    }

    public void MarkAsFailed(string errorMessage)
    {
        Status = NotificationStatus.Failed;
        ErrorMessage = errorMessage;
        UpdatedAt = DateTime.UtcNow;
    }

    public void IncrementRetryCount()
    {
        RetryCount++;
        UpdatedAt = DateTime.UtcNow;
    }

    public void MarkAsPending()
    {
        Status = NotificationStatus.Pending;
        UpdatedAt = DateTime.UtcNow;
    }
}

public enum NotificationChannel
{
    Email = 1,
    Sms = 2,
    Push = 3
}

public enum NotificationStatus
{
    Pending = 1,
    Sent = 2,
    Failed = 3,
    DeadLettered = 4
}
