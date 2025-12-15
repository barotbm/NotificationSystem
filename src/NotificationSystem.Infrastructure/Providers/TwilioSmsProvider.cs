using NotificationSystem.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace NotificationSystem.Infrastructure.Providers;

/// <summary>
/// Mock/pseudo implementation of SMS provider (Twilio, AWS SNS, etc.)
/// </summary>
public class TwilioSmsProvider : ISmsProvider
{
    private readonly ILogger<TwilioSmsProvider> _logger;
    private readonly HttpClient _httpClient;

    public string ProviderId => "Twilio";

    public TwilioSmsProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<TwilioSmsProvider> logger)
    {
        _httpClient = httpClientFactory.CreateClient("Twilio");
        _logger = logger;
    }

    public async Task<ProviderResult> SendSmsAsync(
        string phoneNumber,
        string message,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        var startTime = DateTime.UtcNow;

        try
        {
            _logger.LogInformation(
                "Sending SMS via Twilio. PhoneNumber: {PhoneNumber}, CorrelationId: {CorrelationId}",
                phoneNumber, correlationId);

            // TODO: In production, make actual API call to Twilio
            // var response = await _httpClient.PostAsJsonAsync("/Messages.json", new
            // {
            //     To = phoneNumber,
            //     From = _twilioPhoneNumber,
            //     Body = message
            // }, cancellationToken);

            await Task.Delay(Random.Shared.Next(100, 300), cancellationToken);

            var isSuccess = Random.Shared.Next(100) < 93; // 93% success rate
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
                var isTransient = Random.Shared.Next(100) < 70;

                return new ProviderResult(
                    IsSuccess: false,
                    ErrorMessage: isTransient ? "Service unavailable" : "Invalid phone number",
                    IsTransientError: isTransient,
                    ProviderId: ProviderId,
                    ResponseTimeMs: responseTime);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error sending SMS via Twilio. CorrelationId: {CorrelationId}",
                correlationId);

            return new ProviderResult(
                IsSuccess: false,
                ErrorMessage: ex.Message,
                IsTransientError: true,
                ProviderId: ProviderId);
        }
    }
}
