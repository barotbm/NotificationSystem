using NotificationSystem.Domain.Entities;

namespace NotificationSystem.Application.DTOs;

public class CreateNotificationRequest
{
    public string UserId { get; set; } = string.Empty;
    public NotificationChannel Channel { get; set; }
    public string Recipient { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public Dictionary<string, string>? Metadata { get; set; }
    
    /// <summary>
    /// Client-provided idempotency key to prevent duplicate sends.
    /// Should be unique per logical notification (e.g., order_confirmation_{orderId})
    /// </summary>
    public string IdempotencyKey { get; set; } = string.Empty;
    
    public DateTime? ScheduledAt { get; set; }
}

public class NotificationResponse
{
    public Guid NotificationId { get; set; }
    public NotificationStatus Status { get; set; }
    public string Message { get; set; } = string.Empty;
}
