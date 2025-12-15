using NotificationSystem.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace NotificationSystem.Infrastructure.Providers;

/// <summary>
/// Mock/pseudo implementation of push notification provider (FCM, APNS, etc.)
/// </summary>
public class FirebasePushProvider : IPushProvider
{
    private readonly ILogger<FirebasePushProvider> _logger;
    private readonly HttpClient _httpClient;

    public string ProviderId => "Firebase-FCM";

    public FirebasePushProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<FirebasePushProvider> logger)
    {
        _httpClient = httpClientFactory.CreateClient("Firebase");
        _logger = logger;
    }

    public async Task<ProviderResult> SendPushAsync(
        string deviceToken,
        string title,
        string body,
        Dictionary<string, string> data,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        var startTime = DateTime.UtcNow;

        try
        {
            _logger.LogInformation(
                "Sending push notification via Firebase. DeviceToken: {DeviceToken}, CorrelationId: {CorrelationId}",
                deviceToken, correlationId);

            // TODO: In production, make actual API call to FCM
            // var message = new
            // {
            //     Token = deviceToken,
            //     Notification = new { Title = title, Body = body },
            //     Data = data
            // };
            // var response = await _httpClient.PostAsJsonAsync("/v1/projects/{projectId}/messages:send", message);

            await Task.Delay(Random.Shared.Next(50, 150), cancellationToken);

            var isSuccess = Random.Shared.Next(100) < 90; // 90% success rate
            var responseTime = (int)(DateTime.UtcNow - startTime).TotalMilliseconds;

            if (isSuccess)
            {
                return new ProviderResult(
                    IsSuccess: true,
                    ProviderId: ProviderId,
                    ResponseTimeMs: responseTime);
            }
            else
            {
                var isTransient = Random.Shared.Next(100) < 60;

                return new ProviderResult(
                    IsSuccess: false,
                    ErrorMessage: isTransient ? "FCM service unavailable" : "Invalid device token",
                    IsTransientError: isTransient,
                    ProviderId: ProviderId,
                    ResponseTimeMs: responseTime);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error sending push notification via Firebase. CorrelationId: {CorrelationId}",
                correlationId);

            return new ProviderResult(
                IsSuccess: false,
                ErrorMessage: ex.Message,
                IsTransientError: true,
                ProviderId: ProviderId);
        }
    }
}
