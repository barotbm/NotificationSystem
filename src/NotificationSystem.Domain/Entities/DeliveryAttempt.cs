namespace NotificationSystem.Domain.Entities;

/// <summary>
/// Tracks each delivery attempt for observability and debugging.
/// Critical for understanding delivery patterns and provider reliability.
/// </summary>
public class DeliveryAttempt
{
    public Guid Id { get; init; }
    public Guid NotificationId { get; init; }
    public int AttemptNumber { get; init; }
    public DateTime AttemptedAt { get; init; }
    public bool IsSuccess { get; init; }
    public string? ErrorMessage { get; init; }
    public string? ProviderResponse { get; init; }
    public string ProviderId { get; init; } = string.Empty; // e.g., "SendGrid", "Twilio"
    public int ResponseTimeMs { get; init; }
    
    /// <summary>
    /// Correlation ID for distributed tracing
    /// </summary>
    public string CorrelationId { get; init; } = string.Empty;
}
