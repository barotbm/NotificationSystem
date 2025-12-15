namespace NotificationSystem.Domain.Interfaces;

/// <summary>
/// Abstraction for email delivery providers (SendGrid, AWS SES, etc.)
/// Implementations should handle provider-specific API calls and error mapping.
/// </summary>
public interface IEmailProvider
{
    string ProviderId { get; }
    
    /// <summary>
    /// Sends an email. Should throw on transient errors (for retry) and return false on permanent errors.
    /// </summary>
    /// <returns>True if sent successfully, false if permanent failure</returns>
    Task<ProviderResult> SendEmailAsync(
        string recipient, 
        string subject, 
        string body, 
        string correlationId,
        CancellationToken cancellationToken = default);
}

public record ProviderResult(
    bool IsSuccess,
    string? ErrorMessage = null,
    bool IsTransientError = false,
    string? ProviderId = null,
    int ResponseTimeMs = 0);
