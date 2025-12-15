namespace NotificationSystem.Domain.Interfaces;

/// <summary>
/// Abstraction for push notification providers (FCM, APNS, etc.)
/// </summary>
public interface IPushProvider
{
    string ProviderId { get; }
    
    Task<ProviderResult> SendPushAsync(
        string deviceToken, 
        string title, 
        string body, 
        Dictionary<string, string> data,
        string correlationId,
        CancellationToken cancellationToken = default);
}
