namespace NotificationSystem.Domain.Interfaces;

/// <summary>
/// Abstraction for SMS delivery providers (Twilio, AWS SNS, etc.)
/// </summary>
public interface ISmsProvider
{
    string ProviderId { get; }
    
    Task<ProviderResult> SendSmsAsync(
        string phoneNumber, 
        string message, 
        string correlationId,
        CancellationToken cancellationToken = default);
}
